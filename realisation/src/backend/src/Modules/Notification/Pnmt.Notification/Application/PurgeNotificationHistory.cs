namespace Pnmt.Notification.Application;

/// <summary>Efface l'historique d'envoi de plus de six mois (DAT §7) ; rejouable sans effet.</summary>
public sealed record PurgeNotificationHistory;
