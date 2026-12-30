using Pnmt.Audit.Domain;

namespace Pnmt.Audit.Application;

public interface IAuditEntryStore
{
    /// <summary>Ajoute l'entrée ; sans effet si <c>(id, occurred_at)</c> est déjà enregistré.</summary>
    Task AppendAsync(AuditEntry entry, CancellationToken ct);
}
