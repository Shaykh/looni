namespace Pnmt.Notification.Domain;

/// <summary>État d'un envoi (DAT §8.8).</summary>
public enum NotificationStatus
{
    Pending,
    Sent,
    Failed,
    Skipped,
}
