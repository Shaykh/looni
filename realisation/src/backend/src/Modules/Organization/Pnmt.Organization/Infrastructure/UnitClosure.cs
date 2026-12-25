namespace Pnmt.Organization.Infrastructure;

/// <summary>Couple ancêtre-descendant ; chaque unité est son propre ancêtre à la profondeur 0.</summary>
public sealed class UnitClosure
{
    public Guid AncestorId { get; private set; }

    public Guid DescendantId { get; private set; }

    public int Depth { get; private set; }
}
