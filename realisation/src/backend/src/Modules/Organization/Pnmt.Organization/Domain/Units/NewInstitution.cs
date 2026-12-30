namespace Pnmt.Organization.Domain.Units;

/// <summary>Établissement à enregistrer (RG-001).</summary>
public sealed record NewInstitution(
    UnitType Type, string Name, string Acronym, Sector Sector, string? City = null, string? Website = null);
