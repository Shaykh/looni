using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Pnmt.Infrastructure.Common.Scheduling;
using Wolverine;

namespace Pnmt.Notification.Application.Jobs;

/// <summary>Purge quotidienne de l'historique d'envoi (DAT §7).</summary>
public sealed class NotificationHistoryPurgeJob(
    IServiceScopeFactory scopes,
    IConfiguration configuration,
    IHostApplicationLifetime lifetime,
    TimeProvider clock,
    ILogger<NotificationHistoryPurgeJob> logger) : DailyJob(configuration, lifetime, clock, logger)
{
    public override string Schema => NotificationModule.Name;

    public override string Name => "notification-history-purge";

    protected override async Task<int> RunAsync(DateOnly today, CancellationToken ct)
    {
        var scope = scopes.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            // Une exception remonte : la tâche est réessayée, le jour n'est pas marqué.
            await scope.ServiceProvider.GetRequiredService<IMessageBus>()
                .InvokeAsync(new PurgeNotificationHistory(), ct).ConfigureAwait(false);
        }

        return 0;
    }
}
