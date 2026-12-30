using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Pnmt.Notification.Application;
using Pnmt.Notification.Domain;

namespace Pnmt.Notification.Infrastructure;

/// <summary>
/// Singleton qui ouvre sa propre portée et ses propres transactions : l'état d'un envoi en échec doit être
/// enregistré alors que l'exception remonte, ce qu'une transaction Wolverine annulerait.
/// </summary>
/// <remarks>
/// SMTP n'est pas transactionnel : un arrêt entre l'acceptation du courriel par le serveur et la validation qui
/// suit laisse l'état antérieur, et la reprise renvoie le courriel (même <c>Message-ID</c>).
/// </remarks>
public sealed partial class NotificationDeliveries(
    IServiceScopeFactory scopes, TimeProvider clock, ILogger<NotificationDeliveries> logger) : INotificationDeliveries
{
    public const int PurgeBatchSize = 1000;

    public async Task DeliverOnceAsync(
        NotificationKey key, Func<CancellationToken, Task<NotificationStatus>> deliver, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(deliver);

        var scope = scopes.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();

            // Validée aussitôt : la ligne existe même si l'envoi échoue, et deux traitements se la disputent.
            await db.Database.ExecuteSqlAsync(
                $"""
                 INSERT INTO notification.notification (id, source_event_id, template_code, recipient_user_id, status, created_at)
                 VALUES ({Guid.CreateVersion7()}, {key.SourceEventId}, {key.TemplateCode}, {key.RecipientUserId}, 'pending', {clock.GetUtcNow()})
                 ON CONFLICT (source_event_id, template_code, recipient_user_id) DO NOTHING
                 """,
                ct).ConfigureAwait(false);

            var transaction = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
            await using (transaction.ConfigureAwait(false))
            {
                var record = (await db.Notifications
                    .FromSql(
                        $"""
                         SELECT * FROM notification.notification
                         WHERE source_event_id = {key.SourceEventId} AND template_code = {key.TemplateCode}
                           AND recipient_user_id = {key.RecipientUserId}
                         FOR UPDATE
                         """)
                    .ToListAsync(ct)
                    .ConfigureAwait(false))
                    .Single();
                if (record.IsSettled)
                {
                    return;
                }

                NotificationStatus status;
                try
                {
                    status = await deliver(ct).ConfigureAwait(false);
                }
                catch (Exception)
                {
                    record.Record(NotificationStatus.Failed, clock.GetUtcNow());
                    await db.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
                    await transaction.CommitAsync(CancellationToken.None).ConfigureAwait(false);
                    throw;
                }

                // Sans le jeton d'arrêt : un courriel parti doit être noté.
                record.Record(status, clock.GetUtcNow());
                await db.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
                await transaction.CommitAsync(CancellationToken.None).ConfigureAwait(false);
                if (status == NotificationStatus.Failed)
                {
                    LogAbandoned(logger, record.Id, key.TemplateCode, key.RecipientUserId);
                }
            }
        }
    }

    public async Task<int> PurgeCreatedBeforeAsync(DateTimeOffset cutoff, CancellationToken ct)
    {
        var scope = scopes.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
            var total = 0;
            int deleted;
            do
            {
                // Un lot par transaction ; une ligne en cours d'envoi est laissée pour le lendemain.
                deleted = await db.Database.ExecuteSqlAsync(
                    $"""
                     DELETE FROM notification.notification
                     WHERE id IN (
                         SELECT id FROM notification.notification
                         WHERE created_at < {cutoff}
                         ORDER BY created_at
                         LIMIT {PurgeBatchSize}
                         FOR UPDATE SKIP LOCKED)
                     """,
                    ct).ConfigureAwait(false);
                total += deleted;
            }
            while (deleted == PurgeBatchSize);

            return total;
        }
    }

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Notification {NotificationId} ({TemplateCode}) to user {RecipientUserId} abandoned: address refused")]
    private static partial void LogAbandoned(
        ILogger logger, Guid notificationId, string templateCode, Guid recipientUserId);
}
