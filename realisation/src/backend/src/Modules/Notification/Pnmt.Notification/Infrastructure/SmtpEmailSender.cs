using System.Collections.Frozen;
using MailKit.Net.Smtp;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using Pnmt.Notification.Application;
using Pnmt.Notification.Domain;
using Pnmt.Notification.Templates;

namespace Pnmt.Notification.Infrastructure;

/// <summary>Envoi par MailKit, sans journal de protocole (il porterait adresses et contenus).</summary>
public sealed partial class SmtpEmailSender(IOptions<SmtpOptions> options, ILogger<SmtpEmailSender> logger)
    : IEmailSender
{
    /// <summary>Codes étendus (RFC 3463) qui désignent la boîte du destinataire.</summary>
    private static readonly FrozenSet<string> MailboxRefusals =
        new[] { "5.1.1", "5.1.2", "5.1.3", "5.1.6", "5.1.10", "5.2.1" }.ToFrozenSet(StringComparer.Ordinal);

    public async Task<NotificationStatus> SendAsync(
        string address, EmailContent content, NotificationKey key, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(key);

        var settings = options.Value;
        if (!settings.IsComplete)
        {
            throw new SmtpDeliveryException("SMTP is not configured on this host (Pnmt:Smtp).");
        }

        if (!MailboxAddress.TryParse(address, out var recipient))
        {
            LogInvalidAddress(logger, key.RecipientUserId);
            return NotificationStatus.Failed;
        }

        using var message = Write(settings, recipient, content, key);
        return await TransmitAsync(settings, message, key.RecipientUserId, ct).ConfigureAwait(false);
    }

    private static MimeMessage Write(SmtpOptions settings, MailboxAddress recipient, EmailContent content, NotificationKey key)
    {
        var from = MailboxAddress.Parse(settings.From);
        var message = new MimeMessage
        {
            Subject = content.Subject,
            // Stable d'une tentative à l'autre : le relais ou la messagerie peut écarter un doublon.
            MessageId = $"{key.SourceEventId:N}.{key.TemplateCode}.{key.RecipientUserId:N}@{from.Domain}",
            Body = new TextPart("plain") { Text = content.Body },
        };
        message.From.Add(from);
        message.To.Add(recipient);
        return message;
    }

    private async Task<NotificationStatus> TransmitAsync(
        SmtpOptions settings, MimeMessage message, Guid recipientUserId, CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(settings.TimeoutSeconds));
        using var client = new SmtpClient { Timeout = settings.TimeoutSeconds * 1000 };
        try
        {
            await client.ConnectAsync(settings.Host, settings.Port, settings.Security, deadline.Token)
                .ConfigureAwait(false);
            if (!string.IsNullOrEmpty(settings.UserName))
            {
                await client.AuthenticateAsync(settings.UserName, settings.Password!, deadline.Token)
                    .ConfigureAwait(false);
            }

            await client.SendAsync(new SmtpSendRequest(message), deadline.Token).ConfigureAwait(false);
        }
        catch (SmtpCommandException exception) when (IsPermanentRefusal(exception))
        {
            LogRefused(logger, recipientUserId, (int)exception.StatusCode);
            return NotificationStatus.Failed;
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            var status = exception is SmtpCommandException command ? $", status {(int)command.StatusCode}" : string.Empty;
#pragma warning disable MA0054 // L'exception d'origine peut porter l'adresse : elle n'est pas transmise, volontairement.
            throw new SmtpDeliveryException($"SMTP delivery failed ({exception.GetType().Name}{status}).");
#pragma warning restore MA0054
        }

        try
        {
            await client.DisconnectAsync(quit: true, deadline.Token).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            // Le courriel est accepté : une erreur ici ne doit pas provoquer un second envoi.
            LogDisconnectFailed(logger, exception.GetType().Name);
        }

        return NotificationStatus.Sent;
    }

    // Refus définitif de l'adresse seulement (Guide A11) : un 550 sans code étendu désignant la boîte peut venir
    // du relais ou d'une politique, à retenter puis à rejouer depuis la file de rejet.
    private static bool IsPermanentRefusal(SmtpCommandException exception) =>
        exception.ErrorCode == SmtpErrorCode.RecipientNotAccepted
        && (int)exception.StatusCode >= 500
        && MailboxRefusals.Contains(EnhancedCode(exception.ResponseText));

    // MailKit n'expose pas le code étendu : il ouvre le texte de la réponse, sans le code à trois chiffres.
    private static string EnhancedCode(string? responseText)
    {
        var text = (responseText ?? string.Empty).TrimStart();
        var end = 0;
        while (end < text.Length && !char.IsWhiteSpace(text[end]))
        {
            end++;
        }

        return text[..end];
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The address of user {RecipientUserId} is not a valid mailbox")]
    private static partial void LogInvalidAddress(ILogger logger, Guid recipientUserId);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "The SMTP server permanently refused the address of user {RecipientUserId} (status {Status})")]
    private static partial void LogRefused(ILogger logger, Guid recipientUserId, int status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "SMTP disconnection failed after delivery ({Error})")]
    private static partial void LogDisconnectFailed(ILogger logger, string error);
}
