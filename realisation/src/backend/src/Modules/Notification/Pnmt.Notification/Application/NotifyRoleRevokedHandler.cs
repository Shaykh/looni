using Pnmt.Access.Contracts.IntegrationEvents;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Notification.Templates;

namespace Pnmt.Notification.Application;

public static class NotifyRoleRevokedHandler
{
    public static Task Handle(
        IntegrationEventEnvelope<RoleRevokedV1> message, IIntegrationCommandPublisher commands, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);

        var payload = message.Payload;
        return commands.SendAsync(
            TemplateCodes.RoleChanged,
            payload.UserId,
            message,
            ct,
            (TemplateVariables.Change, TemplateVariables.Revoked),
            (TemplateVariables.Role, payload.Role),
            (TemplateVariables.RevocationReason, payload.Reason),
            (TemplateVariables.EndDate, payload.EndDate));
    }
}
