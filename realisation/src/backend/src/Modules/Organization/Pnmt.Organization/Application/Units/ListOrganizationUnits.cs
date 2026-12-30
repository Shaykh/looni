// Un fichier par cas d'usage (Guide A4) : commande, validateur, handler.
#pragma warning disable MA0048
using FluentValidation;
using Pnmt.Organization.Domain.Units;
using Pnmt.SharedKernel;

namespace Pnmt.Organization.Application.Units;

/// <summary><c>listOrganizationUnits</c> et, actives seulement, <c>listPublicOrganizations</c>.</summary>
public sealed record ListOrganizationUnitsQuery(
    Guid? ParentId, bool RootsOnly, UnitType? Type, bool IncludeInactive, string? Search);

public sealed class ListOrganizationUnitsValidator : AbstractValidator<ListOrganizationUnitsQuery>
{
    public ListOrganizationUnitsValidator() =>
        RuleFor(q => q.RootsOnly)
            .Must((query, rootsOnly) => !rootsOnly || query.ParentId is null)
            .WithMessage("Incompatible avec une unité parente.");
}

public static class ListOrganizationUnitsHandler
{
    public static async Task<Result<OrganizationUnitDto[]>> Handle(
        ListOrganizationUnitsQuery query, IUnitStore units, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(units);

        var found = await units.ListAsync(
            new UnitFilter(query.ParentId, query.RootsOnly, query.Type, query.IncludeInactive, query.Search), ct).ConfigureAwait(false);
        return found.Select(OrganizationUnitDto.From).ToArray();
    }
}
