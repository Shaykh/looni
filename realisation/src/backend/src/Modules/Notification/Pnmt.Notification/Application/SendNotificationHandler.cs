using Pnmt.Access.Contracts;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Notification.Contracts.Commands;
using Pnmt.Notification.Domain;
using Pnmt.Notification.Templates;

namespace Pnmt.Notification.Application;

public static class SendNotificationHandler
{
    public static Task Handle(
        IntegrationCommandEnvelope<SendNotificationV1> message,
        INotificationDeliveries deliveries,
        NotificationComposer composer,
        IAccessModule access,
        IEmailSender sender,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);

        var command = message.Payload;
        var key = new NotificationKey(
            message.CausationId ?? message.EventId, command.TemplateCode, command.RecipientUserId);

        return deliveries.DeliverOnceAsync(
            key,
            async token =>
            {
                var contact = await access.GetContactAsync(command.RecipientUserId, token).ConfigureAwait(false);
                if (contact is null
                    || (!TemplateCodes.IsMandatory(command.TemplateCode) && !contact.EmailNotificationsEnabled))
                {
                    return NotificationStatus.Skipped;
                }

                var content = await composer.ComposeAsync(command, message.ScopeUnitId, token).ConfigureAwait(false);
                return await sender.SendAsync(contact.Email, content, key, token).ConfigureAwait(false);
            },
            ct);
    }
}
