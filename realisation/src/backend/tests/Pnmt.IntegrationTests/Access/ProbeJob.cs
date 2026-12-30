using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Pnmt.Infrastructure.Common.Scheduling;

namespace Pnmt.IntegrationTests.Access;

/// <summary>Tâche sans travail, dont le test choisit le nombre d'échecs ; marquée dans le schéma <c>access</c>.</summary>
public sealed class ProbeJob(IConfiguration configuration, IHostApplicationLifetime lifetime, TimeProvider clock)
    : DailyJob(configuration, lifetime, clock, NullLogger.Instance)
{
    public const string JobName = "probe";

    public int Failures { get; set; }

    public override string Schema => "access";

    public override string Name => JobName;

    protected override Task<int> RunAsync(DateOnly today, CancellationToken ct) => Task.FromResult(Failures);
}
