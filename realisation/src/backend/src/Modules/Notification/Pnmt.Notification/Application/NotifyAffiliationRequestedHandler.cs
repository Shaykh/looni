using Pnmt.Access.Contracts;
using Pnmt.Access.Contracts.IntegrationEvents;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Notification.Templates;

namespace Pnmt.Notification.Application;

public static class NotifyAffiliationRequestedHandler
{
    public static async Task Handle(
        IntegrationEventEnvelope<AffiliationRequestedV1> message,
        IAccessModule access,
        IIntegrationCommandPublisher commands,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);

        var payload = message.Payload;
        var admins = await access.GetInstitutionAdminIdsAsync(payload.InstitutionId, ct).ConfigureAwait(false);

        // Le demandeur ne peut pas traiter sa propre demande (RG-035) : rien à lui signaler.
        foreach (var admin in admins.Where(id => id != payload.UserId))
        {
            await commands.SendAsync(
                TemplateCodes.AffiliationRequested,
                admin,
                message,
                ct,
                (TemplateVariables.RequestId, payload.RequestId),
                (TemplateVariables.InstitutionId, payload.InstitutionId),
                (TemplateVariables.AffiliationStatus, payload.AffiliationStatus)).ConfigureAwait(false);
        }
    }
}
