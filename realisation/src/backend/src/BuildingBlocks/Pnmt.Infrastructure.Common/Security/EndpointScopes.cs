using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;

namespace Pnmt.Infrastructure.Common.Security;

/// <summary>
/// Portées utilisables pour la requête courante : celles des seuls rôles utilisables admis par la politique de
/// l'endpoint.
/// </summary>
/// <param name="IsGlobal">Toute unité (<c>national-admin</c> admis par la politique).</param>
/// <param name="UnitIds">Unités couvertes, descendants compris ; vide si <paramref name="IsGlobal"/>.</param>
public sealed record EndpointScopes(bool IsGlobal, IReadOnlyList<Guid> UnitIds)
{
    /// <summary>Aucune portée : hors contexte HTTP, sans politique identifiable ou sans rôle admis.</summary>
    public static EndpointScopes None { get; } = new(IsGlobal: false, []);

    public static EndpointScopes Of(HttpContext? context)
    {
        if (context?.GetEndpoint() is not { } endpoint
            || endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null
            || context.Features.Get<Subject>() is not { } subject)
        {
            return None;
        }

        var policies = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()
            .Select(data => RolePolicies.For(data.Policy ?? string.Empty))
            .Where(roles => roles.Count > 0)
            .ToArray();
        if (policies.Length == 0)
        {
            return None;
        }

        // Plusieurs politiques s'exigent toutes : seuls les rôles admis par chacune comptent.
        var usable = subject.UsableAssignments(ClaimsCurrentUser.HasSecondFactor(context.User))
            .Where(assignment => policies.All(roles => roles.Contains(assignment.Role, StringComparer.Ordinal)))
            .ToArray();
        if (usable.Any(assignment => string.Equals(assignment.Role, Role.NationalAdmin, StringComparison.Ordinal)))
        {
            return new EndpointScopes(IsGlobal: true, []);
        }

        // Une portée nulle n'est pas un accès global (D7).
        return new EndpointScopes(
            IsGlobal: false, [.. usable.Select(assignment => assignment.ScopeUnitId).OfType<Guid>().Distinct()]);
    }
}
