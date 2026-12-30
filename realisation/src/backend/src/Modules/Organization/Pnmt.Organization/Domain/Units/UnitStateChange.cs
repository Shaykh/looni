namespace Pnmt.Organization.Domain.Units;

/// <summary>Avant et après d'une modification historisée.</summary>
public sealed record UnitStateChange(UnitState Before, UnitState After);
