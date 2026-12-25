using Microsoft.EntityFrameworkCore;
using Pnmt.Audit.Application;
using Pnmt.Audit.Domain;

namespace Pnmt.Audit.Infrastructure;

public sealed class AuditEntryStore(AuditDbContext db) : IAuditEntryStore
{
    public async Task AppendAsync(AuditEntry entry, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(entry);

        var roles = entry.ActorRoles.ToArray();

        // Une seule instruction, sans effet au rejeu : EF Core ne sait pas exprimer ON CONFLICT.
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO audit.audit_entry
                (id, occurred_at, actor_user_id, actor_roles, action, resource_type, resource_id, scope_unit_id,
                 ip, user_agent, correlation_id, before, after, outcome)
            VALUES
                ({entry.Id}, {entry.OccurredAt}, {entry.ActorUserId}, {roles}, {entry.Action}, {entry.ResourceType},
                 {entry.ResourceId}, {entry.ScopeUnitId}, {entry.Ip}, {entry.UserAgent}, {entry.CorrelationId},
                 CAST({entry.Before} AS jsonb), CAST({entry.After} AS jsonb), {entry.Outcome})
            ON CONFLICT (id, occurred_at) DO NOTHING
            """,
            ct).ConfigureAwait(false);
    }
}
