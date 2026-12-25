using System.Net;
using Pnmt.Audit.Domain;
using Pnmt.Infrastructure.Common.Auditing;

namespace Pnmt.Audit.Application;

public static class RecordAuditEntryHandler
{
    public static Task Handle(RecordAuditEntry message, IAuditEntryStore store, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(store);

        return store.AppendAsync(
            new AuditEntry
            {
                Id = message.Id,
                OccurredAt = message.OccurredAt,
                ActorUserId = message.ActorUserId,
                ActorRoles = message.ActorRoles,
                Action = message.Action,
                ResourceType = message.ResourceType,
                ResourceId = message.ResourceId,
                ScopeUnitId = message.ScopeUnitId,
                Ip = IPAddress.TryParse(message.Ip, out var ip) ? ip : null,
                UserAgent = message.UserAgent,
                CorrelationId = message.CorrelationId,
                Before = message.Before,
                After = message.After,
                Outcome = message.Outcome,
            },
            ct);
    }
}
