using Pnmt.Access.Contracts.IntegrationEvents;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Notification.Templates;

namespace Pnmt.Notification.Application;

public static class NotifyAffiliationExpiringHandler
{
    public static Task Handle(
        IntegrationEventEnvelope<AffiliationExpiringV1> message, IIntegrationCommandPublisher commands, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);

        var payload = message.Payload;
        return commands.SendAsync(
            TemplateCodes.AffiliationExpiring,
            payload.UserId,
            message,
            ct,
            (TemplateVariables.InstitutionId, payload.InstitutionId),
            (TemplateVariables.EndDate, payload.EndDate));
    }
}
