using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Pnmt.Infrastructure.Common.Scheduling;

namespace Pnmt.Audit.Application.Jobs;

/// <summary>Partitions d'audit des trois mois suivants (DAT §8.8).</summary>
public sealed partial class EnsureAuditPartitions(
    IServiceScopeFactory scopes,
    IConfiguration configuration,
    IHostApplicationLifetime lifetime,
    TimeProvider clock,
    ILogger<EnsureAuditPartitions> logger) : DailyJob(configuration, lifetime, clock, logger)
{
    private const int MonthsAhead = 3;

    public override string Schema => AuditModule.Name;

    public override string Name => "audit-partitions";

    protected override async Task<int> RunAsync(DateOnly today, CancellationToken ct)
    {
        var failures = 0;
        var current = new DateOnly(today.Year, today.Month, 1);
        for (var offset = 1; offset <= MonthsAhead; offset++)
        {
            var month = current.AddMonths(offset);
            try
            {
                var scope = scopes.CreateAsyncScope();
                await using (scope.ConfigureAwait(false))
                {
                    var partitions = scope.ServiceProvider.GetRequiredService<IAuditPartitions>();
                    if (!await partitions.EnsureAsync(month, ct).ConfigureAwait(false))
                    {
                        failures++;
                        LogBlockedByDefault(logger, month.Year, month.Month);
                    }
                }
            }
            catch (Exception exception) when (!ct.IsCancellationRequested)
            {
                failures++;
                LogFailed(logger, exception, month.Year, month.Month);
            }
        }

        return failures;
    }

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Audit partition {Year}-{Month} not created: the default partition already holds rows of that month")]
    private static partial void LogBlockedByDefault(ILogger logger, int year, int month);

    [LoggerMessage(Level = LogLevel.Error, Message = "Audit partition {Year}-{Month} not created")]
    private static partial void LogFailed(ILogger logger, Exception exception, int year, int month);
}
