using MailKit.Security;
using MimeKit;

namespace Pnmt.Notification.Infrastructure;

/// <summary>Section <c>Pnmt:Smtp</c> ; identifiant et mot de passe sont des secrets hors dépôt.</summary>
public sealed class SmtpOptions
{
    public const string SectionName = "Pnmt:Smtp";

    /// <summary>Au-delà, le traitement du message serait interrompu par le bus (60 s).</summary>
    public const int MaxTimeoutSeconds = 30;

    public string Host { get; set; } = string.Empty;

    public int Port { get; set; } = 587;

    /// <summary><c>StartTls</c> (exigé), <c>SslOnConnect</c> ou <c>None</c> (développement seulement).</summary>
    public SecureSocketOptions Security { get; set; } = SecureSocketOptions.StartTls;

    public string? UserName { get; set; }

    public string? Password { get; set; }

    /// <summary>Adresse d'expédition de la plateforme (RG-251).</summary>
    public string From { get; set; } = string.Empty;

    /// <summary>Délai maximal d'un envoi complet, connexion comprise.</summary>
    public int TimeoutSeconds { get; set; } = 15;

    public bool IsComplete =>
        !string.IsNullOrWhiteSpace(Host)
        && Port is > 0 and <= 65535
        && TimeoutSeconds is > 0 and <= MaxTimeoutSeconds
        && MailboxAddress.TryParse(From, out _)
        && (string.IsNullOrEmpty(UserName) || !string.IsNullOrEmpty(Password))
        && !SendsCredentialsInClear;

    /// <summary>Identifiant sans chiffrement : refusé dans tout environnement.</summary>
    public bool SendsCredentialsInClear =>
        !string.IsNullOrEmpty(UserName) && Security == SecureSocketOptions.None;

    /// <summary>Chiffrement exigé avant tout envoi ; les valeurs opportunistes peuvent rester en clair.</summary>
    public bool RequiresEncryption => Security is SecureSocketOptions.StartTls or SecureSocketOptions.SslOnConnect;
}
