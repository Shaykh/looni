using Pnmt.Access.Contracts.IntegrationEvents;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Notification.Templates;

namespace Pnmt.Notification.Application;

public static class NotifyAffiliationDecidedHandler
{
    public static Task Handle(
        IntegrationEventEnvelope<AffiliationRequestDecidedV1> message, IIntegrationCommandPublisher commands, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);

        var payload = message.Payload;
        return commands.SendAsync(
            TemplateCodes.AffiliationDecided,
            payload.UserId,
            message,
            ct,
            (TemplateVariables.RequestId, payload.RequestId),
            (TemplateVariables.InstitutionId, payload.InstitutionId),
            (TemplateVariables.Decision, payload.Decision));
    }
}
