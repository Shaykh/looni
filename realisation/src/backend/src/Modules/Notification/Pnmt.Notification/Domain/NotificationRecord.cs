using Pnmt.SharedKernel;

namespace Pnmt.Notification.Domain;

/// <summary>Historique d'un envoi : ni adresse, ni objet, ni corps (DAT §8.8).</summary>
public sealed class NotificationRecord : Entity<Guid>
{
    public const int TemplateCodeMaxLength = 60;

    private NotificationRecord(Guid id)
        : base(id)
    {
    }

    public Guid SourceEventId { get; private set; }

    public string TemplateCode { get; private set; } = string.Empty;

    public Guid RecipientUserId { get; private set; }

    public NotificationStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }

    /// <summary>Vrai s'il n'y a plus rien à tenter.</summary>
    public bool IsSettled => Status is NotificationStatus.Sent or NotificationStatus.Skipped;

    public void Record(NotificationStatus status, DateTimeOffset now)
    {
        Status = status;
        SentAt = status == NotificationStatus.Sent ? now : null;
    }
}
