namespace Pnmt.Organization.Domain.Units;

/// <summary>Sous-unité à créer.</summary>
public sealed record NewUnit(UnitType Type, string Name, string? Acronym = null, DateOnly? ValidFrom = null);
