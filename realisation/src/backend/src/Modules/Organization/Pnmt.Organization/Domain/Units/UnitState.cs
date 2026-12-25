namespace Pnmt.Organization.Domain.Units;

/// <summary>Attributs historisés d'une unité (RG-004).</summary>
public sealed record UnitState(string Name, string? Acronym, Guid? ParentId, bool Active, DateOnly? ValidTo);
