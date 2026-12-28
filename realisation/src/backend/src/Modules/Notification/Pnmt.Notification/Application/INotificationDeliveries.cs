using Pnmt.Notification.Domain;

namespace Pnmt.Notification.Application;

/// <summary>Historique des envois, qui garantit un seul courriel par clé.</summary>
public interface INotificationDeliveries
{
    /// <summary>
    /// Appelle <paramref name="deliver"/> si la clé n'est ni envoyée ni écartée, sous verrou de sa ligne, et
    /// enregistre l'état rendu. Une exception laisse l'état <c>failed</c> et remonte, pour la reprise.
    /// </summary>
    Task DeliverOnceAsync(
        NotificationKey key, Func<CancellationToken, Task<NotificationStatus>> deliver, CancellationToken ct);

    /// <summary>Efface par lots les lignes créées avant <paramref name="cutoff"/> ; renvoie leur nombre.</summary>
    Task<int> PurgeCreatedBeforeAsync(DateTimeOffset cutoff, CancellationToken ct);
}
