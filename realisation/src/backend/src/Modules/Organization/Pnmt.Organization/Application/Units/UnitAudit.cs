using Pnmt.Organization.Domain.Units;

namespace Pnmt.Organization.Application.Units;

internal static class UnitAudit
{
    public const string Resource = "organization-unit";

    /// <summary>État utile d'une unité pour le journal (avant et après).</summary>
    public static object State(OrganizationUnit unit) => new
    {
        type = unit.Type.ToCode(),
        unit.Name,
        unit.Acronym,
        unit.ParentId,
        unit.Active,
        unit.ValidTo,
        unit.City,
        unit.Website,
    };
}
