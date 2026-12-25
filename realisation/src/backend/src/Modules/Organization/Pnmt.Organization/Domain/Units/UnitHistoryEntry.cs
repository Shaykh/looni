using Pnmt.SharedKernel;

namespace Pnmt.Organization.Domain.Units;

/// <summary>Trace d'un renommage, déplacement, désactivation ou réactivation (RG-004).</summary>
public sealed class UnitHistoryEntry : Entity<Guid>
{
    private UnitHistoryEntry(Guid id)
        : base(id)
    {
    }

    public Guid UnitId { get; private set; }

    public DateTimeOffset ChangedAt { get; private set; }

    /// <summary>Utilisateur interne ; absent pour un traitement système.</summary>
    public Guid? ChangedBy { get; private set; }

    public UnitStateChange Change { get; private set; } = null!;

    public string Reason { get; private set; } = string.Empty;

    internal static UnitHistoryEntry Record(
        Guid unitId, UnitStateChange change, string reason, Guid? changedBy, DateTimeOffset now) =>
        new(Guid.CreateVersion7())
        {
            UnitId = unitId,
            Change = change,
            Reason = reason,
            ChangedBy = changedBy,
            ChangedAt = now,
        };
}
