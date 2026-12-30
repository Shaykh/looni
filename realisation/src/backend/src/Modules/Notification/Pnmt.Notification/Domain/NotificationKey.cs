namespace Pnmt.Notification.Domain;

/// <summary>Ce qui ne part qu'une fois : un courriel par événement, gabarit et destinataire.</summary>
public sealed record NotificationKey(Guid SourceEventId, string TemplateCode, Guid RecipientUserId);
