// Un fichier par cas d'usage (Guide A4) : commande, validateur, handler.
#pragma warning disable MA0048
using Pnmt.Access.Contracts;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.Organization.Domain;
using Pnmt.Organization.Domain.Units;
using Pnmt.SharedKernel;

namespace Pnmt.Organization.Application.Units;

/// <summary><c>getOrganizationUnitHistory</c> (US-004).</summary>
public sealed record GetOrganizationUnitHistoryQuery(Guid UnitId);

public static class GetOrganizationUnitHistoryHandler
{
    /// <summary>Action de chaque entrée : celle de la commande qui l'a produite.</summary>
    private const string UpdateAction = "organization.update-unit";

    /// <summary>Auteur d'un traitement système, ou compte disparu.</summary>
    private const string SystemActor = "Système";

    public static async Task<Result<HistoryEntryDto[]>> Handle(
        GetOrganizationUnitHistoryQuery query,
        IUnitStore units,
        IScopeGuard scope,
        IAccessModule access,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(units);
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(access);

        if (await units.FindAsync(query.UnitId, ct).ConfigureAwait(false) is null)
        {
            return OrganizationErrors.UnitNotFound;
        }

        var inScope = await scope.CheckAsync(query.UnitId, ct).ConfigureAwait(false);
        if (inScope.IsFailure)
        {
            return inScope.Error;
        }

        var history = await units.HistoryAsync(query.UnitId, ct).ConfigureAwait(false);
        Guid[] authors = [.. history.Select(entry => entry.ChangedBy).OfType<Guid>().Distinct()];
        var names = await access.GetUserDisplayNamesAsync(authors, ct).ConfigureAwait(false);

        return history
            .Select(entry => new HistoryEntryDto(
                entry.ChangedAt,
                UpdateAction,
                entry.ChangedBy is { } author && names.TryGetValue(author, out var name) ? name : SystemActor,
                entry.Reason,
                Changes(entry.Change)))
            .ToArray();
    }

    private static List<HistoryChangeDto> Changes(UnitStateChange change)
    {
        var (before, after) = change;
        HistoryChangeDto[] all =
        [
            new("name", before.Name, after.Name),
            new("acronym", before.Acronym, after.Acronym),
            new("parentId", before.ParentId, after.ParentId),
            new("active", before.Active, after.Active),
            new("validTo", before.ValidTo, after.ValidTo),
        ];
        return [.. all.Where(item => !Equals(item.Before, item.After))];
    }
}
