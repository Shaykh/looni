using System.Text.Json.Serialization;
using Pnmt.Organization.Domain.Units;

namespace Pnmt.Organization.Application.Units;

/// <summary>Schéma <c>OrganizationUnit</c> du contrat.</summary>
public sealed record OrganizationUnitDto(
    Guid Id,
    Guid? ParentId,
    Guid InstitutionId,
    string Type,
    string Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Acronym,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Sector,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? City,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Website,
    bool Active,
    DateOnly ValidFrom,
    DateOnly? ValidTo)
{
    internal static OrganizationUnitDto From(OrganizationUnit unit) => new(
        unit.Id,
        unit.ParentId,
        unit.InstitutionId,
        unit.Type.ToCode(),
        unit.Name,
        unit.Acronym,
        unit.Sector?.ToCode(),
        unit.City,
        unit.Website,
        unit.Active,
        unit.ValidFrom,
        unit.ValidTo);
}
