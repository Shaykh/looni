namespace Pnmt.Organization.Domain.Units;

/// <summary>État d'un parent, lu sous le verrou de l'arbre.</summary>
public sealed record UnitParent(Guid Id, Guid InstitutionId, UnitType Type, bool IsRoot, bool Active);
