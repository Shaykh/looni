using Pnmt.Notification.Domain;
using Pnmt.Notification.Templates;

namespace Pnmt.Notification.Application;

public interface IEmailSender
{
    /// <summary>
    /// <see cref="NotificationStatus.Sent"/>, ou <see cref="NotificationStatus.Failed"/> si l'adresse est refusée
    /// définitivement. Tout autre échec lève une exception sans adresse ni réponse du serveur.
    /// </summary>
    Task<NotificationStatus> SendAsync(string address, EmailContent content, NotificationKey key, CancellationToken ct);
}
