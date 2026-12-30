// Un fichier par cas d'usage (Guide A4) : commande, validateur, handler.
#pragma warning disable MA0048
using Pnmt.Organization.Domain;
using Pnmt.SharedKernel;

namespace Pnmt.Organization.Application.Units;

/// <summary><c>getOrganizationUnit</c>.</summary>
public sealed record GetOrganizationUnitQuery(Guid UnitId);

public static class GetOrganizationUnitHandler
{
    public static async Task<Result<Versioned<OrganizationUnitDto>>> Handle(
        GetOrganizationUnitQuery query, IUnitStore units, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(units);

        var unit = await units.FindAsync(query.UnitId, ct).ConfigureAwait(false);
        return unit is null
            ? OrganizationErrors.UnitNotFound
            : new Versioned<OrganizationUnitDto>(OrganizationUnitDto.From(unit), unit.Version);
    }
}
