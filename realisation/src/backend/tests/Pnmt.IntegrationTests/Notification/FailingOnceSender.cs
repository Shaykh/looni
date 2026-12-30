using Pnmt.Notification.Application;
using Pnmt.Notification.Domain;
using Pnmt.Notification.Infrastructure;
using Pnmt.Notification.Templates;

namespace Pnmt.IntegrationTests.Notification;

/// <summary>Envoi SMTP réel, avec une panne unique pour les adresses désignées.</summary>
public sealed class FailingOnceSender(SmtpEmailSender inner, SendFailures failures) : IEmailSender
{
    public Task<NotificationStatus> SendAsync(
        string address, EmailContent content, NotificationKey key, CancellationToken ct) =>
        failures.Take(address)
            ? throw new SmtpDeliveryException("Test failure.")
            : inner.SendAsync(address, content, key, ct);
}
