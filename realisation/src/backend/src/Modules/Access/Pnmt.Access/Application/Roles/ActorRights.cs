using Pnmt.Access.Domain;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.Organization.Contracts;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Roles;

/// <summary>Contrôles de l'acteur sur une affectation demandée ou existante.</summary>
public static class ActorRights
{
    public static bool IsNational(ICurrentUser user)
    {
        ArgumentNullException.ThrowIfNull(user);
        return user.UsableRoles.Contains(Role.NationalAdmin, StringComparer.Ordinal);
    }

    /// <summary>Une affectation sans portée n'est couverte que pour un <c>national-admin</c>.</summary>
    public static async Task<bool> CoversAsync(
        ICurrentUser user, IScopeGuard scope, Guid? scopeUnitId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scope);
        if (IsNational(user))
        {
            return true;
        }

        return scopeUnitId is { } unit && (await scope.CheckAsync(unit, ct).ConfigureAwait(false)).IsSuccess;
    }

    /// <summary>
    /// Nouvelle affectation : rôle attribuable (403), portée requise ou interdite (422), portée dans celle de l'acteur
    /// (403), puis unité existante et active (422). L'ordre évite de révéler une unité hors portée.
    /// </summary>
    /// <param name="prefix">Chemin des champs en erreur, vide ou terminé par un point.</param>
    public static async Task<Result> CheckGrantAsync(
        ICurrentUser user,
        IScopeGuard scope,
        IOrganizationModule organization,
        RoleInput input,
        DateOnly today,
        string prefix,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(organization);
        var national = IsNational(user);
        if (!RoleRules.CanManage(national, input.Role))
        {
            return AccessErrors.RoleNotAssignable;
        }

        if (input.EndDate < today)
        {
            return AccessErrors.Invalid(prefix + "endDate", "La date de fin est passée.");
        }

        if (input.ScopeUnitId is not { } unitId)
        {
            return RoleRules.ScopeRequired(national, input.Role)
                ? AccessErrors.Invalid(prefix + "scopeUnitId", "La portée est obligatoire pour ce rôle.")
                : Result.Success();
        }

        // Sécurité §2 : national-admin est global, reader n'a pas de portée.
        if (input.Role is Role.NationalAdmin or Role.Reader)
        {
            return AccessErrors.Invalid(prefix + "scopeUnitId", "Ce rôle n'admet aucune portée.");
        }

        if (!national)
        {
            var inScope = await scope.CheckAsync(unitId, ct).ConfigureAwait(false);
            if (inScope.IsFailure)
            {
                return inScope;
            }
        }

        var unit = await organization.GetUnitAsync(unitId, ct).ConfigureAwait(false);
        if (unit is not { Active: true })
        {
            return AccessErrors.Invalid(prefix + "scopeUnitId", "Unité inconnue ou inactive.");
        }

        return RoleRules.ScopeIsInstitution(input.Role) && unit.ParentId is not null
            ? AccessErrors.Invalid(prefix + "scopeUnitId", "La portée de ce rôle est un établissement.")
            : Result.Success();
    }
}
