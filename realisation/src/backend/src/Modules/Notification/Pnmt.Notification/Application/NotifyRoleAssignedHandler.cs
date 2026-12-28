using Pnmt.Access.Contracts.IntegrationEvents;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Notification.Templates;

namespace Pnmt.Notification.Application;

public static class NotifyRoleAssignedHandler
{
    public static Task Handle(
        IntegrationEventEnvelope<RoleAssignedV1> message, IIntegrationCommandPublisher commands, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);

        var payload = message.Payload;
        return commands.SendAsync(
            TemplateCodes.RoleChanged,
            payload.UserId,
            message,
            ct,
            (TemplateVariables.Change, TemplateVariables.Assigned),
            (TemplateVariables.Role, payload.Role),
            (TemplateVariables.ScopeUnitId, payload.ScopeUnitId),
            (TemplateVariables.EndDate, payload.EndDate));
    }
}
