namespace Pnmt.Notification.Infrastructure;

/// <summary>
/// Échec d'envoi à retenter. Sans exception interne ni réponse du serveur, qui peuvent porter l'adresse du
/// destinataire : le bus journalise et conserve ce message.
/// </summary>
public sealed class SmtpDeliveryException : Exception
{
    public SmtpDeliveryException()
    {
    }

    public SmtpDeliveryException(string message)
        : base(message)
    {
    }

    public SmtpDeliveryException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
