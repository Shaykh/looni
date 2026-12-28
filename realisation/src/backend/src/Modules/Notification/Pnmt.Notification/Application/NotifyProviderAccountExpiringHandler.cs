using Pnmt.Access.Contracts.IntegrationEvents;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Notification.Templates;

namespace Pnmt.Notification.Application;

public static class NotifyProviderAccountExpiringHandler
{
    public static Task Handle(
        IntegrationEventEnvelope<ProviderAccountExpiringV1> message,
        IIntegrationCommandPublisher commands,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);

        var payload = message.Payload;
        return commands.SendAsync(
            TemplateCodes.ProviderAccountExpiring,
            payload.UserId,
            message,
            ct,
            (TemplateVariables.EndDate, payload.EndDate));
    }
}
