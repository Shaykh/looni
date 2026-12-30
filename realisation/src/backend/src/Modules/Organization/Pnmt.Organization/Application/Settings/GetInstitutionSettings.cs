// Un fichier par cas d'usage (Guide A4) : commande, validateur, handler.
#pragma warning disable MA0048
using Pnmt.Infrastructure.Common.Security;
using Pnmt.Organization.Application.Units;
using Pnmt.SharedKernel;

namespace Pnmt.Organization.Application.Settings;

/// <summary><c>getInstitutionSettings</c> (US-005).</summary>
public sealed record GetInstitutionSettingsQuery(Guid UnitId);

public static class GetInstitutionSettingsHandler
{
    public static async Task<Result<Versioned<InstitutionSettingsDto>>> Handle(
        GetInstitutionSettingsQuery query,
        IUnitStore units,
        IInstitutionSettingsStore settings,
        IScopeGuard scope,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);

        var found = await InstitutionLookup.FindSettingsAsync(query.UnitId, units, settings, scope, ct).ConfigureAwait(false);
        return found.IsFailure
            ? found.Error
            : new Versioned<InstitutionSettingsDto>(InstitutionSettingsDto.From(found.Value), found.Value.Version);
    }
}
