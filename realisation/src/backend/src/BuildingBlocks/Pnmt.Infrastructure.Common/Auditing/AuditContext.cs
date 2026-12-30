using Pnmt.SharedKernel;
using Wolverine.Runtime;

namespace Pnmt.Infrastructure.Common.Auditing;

/// <summary>Trace d'une exécution : créée par <see cref="AuditMiddleware.Begin"/>, renseignée par le handler.</summary>
internal sealed class AuditContext(RecordAuditEntry ambient, IWolverineRuntime runtime, TimeProvider clock) : IAuditContext
{
    private string? _resourceType;
    private Guid? _resourceId;
    private Guid? _scopeUnitId;
    private string? _before;
    private string? _after;

    public IWolverineRuntime Runtime => runtime;

    public string Action => ambient.Action;

    /// <summary>Résultat en échec du handler ; tracé après la transaction.</summary>
    public Error? Rejection { get; set; }

    public void SetResource(string resourceType, Guid resourceId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceType);
        _resourceType = resourceType;
        _resourceId = resourceId;
    }

    public void SetScope(Guid? unitId) => _scopeUnitId = unitId;

    public void SetBefore(object state) => _before = AuditRedaction.Serialize(state);

    public void SetAfter(object state) => _after = AuditRedaction.Serialize(state);

    public RecordAuditEntry ToEntry(string outcome)
    {
        // Une commande refusée ou en échec n'a rien changé elle-même (transaction annulée, voir ResultRollbackPolicy) :
        // pas d'état avant/après. Une commande qu'elle aurait appelée garde sa propre transaction et sa propre entrée.
        var succeeded = string.Equals(outcome, AuditOutcome.Success, StringComparison.Ordinal);
        return ambient with
        {
            Id = Guid.CreateVersion7(),
            OccurredAt = clock.GetUtcNow(),
            ResourceType = _resourceType,
            ResourceId = _resourceId,
            ScopeUnitId = _scopeUnitId,
            Before = succeeded ? _before : null,
            After = succeeded ? _after : null,
            Outcome = outcome,
        };
    }
}
