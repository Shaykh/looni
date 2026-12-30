using Microsoft.Extensions.Logging;

namespace Pnmt.Notification.Application;

public static partial class PurgeNotificationHistoryHandler
{
    /// <summary>Durée de l'historique d'envoi (DAT §7).</summary>
    public const int RetentionMonths = 6;

    public static async Task Handle(
        PurgeNotificationHistory command,
        INotificationDeliveries deliveries,
        TimeProvider clock,
        ILogger<PurgeNotificationHistory> logger,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(deliveries);
        ArgumentNullException.ThrowIfNull(clock);

        var cutoff = clock.GetUtcNow().AddMonths(-RetentionMonths);
        var count = await deliveries.PurgeCreatedBeforeAsync(cutoff, ct).ConfigureAwait(false);
        LogPurged(logger, count, cutoff);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Purged {Count} notification(s) created before {Cutoff}")]
    private static partial void LogPurged(ILogger logger, int count, DateTimeOffset cutoff);
}
