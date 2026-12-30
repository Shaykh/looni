using Pnmt.Infrastructure.Common.Security;
using Pnmt.Organization.Application.Units;
using Pnmt.Organization.Domain;
using Pnmt.Organization.Domain.Settings;
using Pnmt.SharedKernel;

namespace Pnmt.Organization.Application.Settings;

internal static class InstitutionLookup
{
    /// <summary>Paramétrage d'un établissement : 404 s'il n'en est pas un, puis contrôle de portée.</summary>
    public static async Task<Result<InstitutionSettings>> FindSettingsAsync(
        Guid unitId, IUnitStore units, IInstitutionSettingsStore settings, IScopeGuard scope, CancellationToken ct)
    {
        var unit = await units.FindAsync(unitId, ct).ConfigureAwait(false);
        if (unit is null || !unit.IsRoot)
        {
            return OrganizationErrors.UnitNotFound;
        }

        var inScope = await scope.CheckAsync(unitId, ct).ConfigureAwait(false);
        if (inScope.IsFailure)
        {
            return inScope.Error;
        }

        var found = await settings.FindAsync(unitId, ct).ConfigureAwait(false);
        return found is null ? OrganizationErrors.UnitNotFound : found;
    }
}
