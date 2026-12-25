namespace Pnmt.Infrastructure.Common.Persistence;

/// <summary>
/// Ligne de la vue <c>organization.v_unit_descendants</c> (unité elle-même comprise). Seule lecture inter-schémas
/// autorisée (DAT §12), pour le filtrage de portée.
/// </summary>
public sealed class UnitDescendant
{
    public Guid AncestorId { get; private set; }

    public Guid DescendantId { get; private set; }
}
