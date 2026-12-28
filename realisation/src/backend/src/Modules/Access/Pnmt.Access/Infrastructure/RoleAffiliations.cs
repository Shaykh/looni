using Pnmt.Access.Application.Affiliations;
using Pnmt.Access.Application.Users;
using Pnmt.Access.Domain.Roles;
using Pnmt.Organization.Contracts;

namespace Pnmt.Access.Infrastructure;

/// <summary>Affiliations implicites (RG-037) tirées d'affectations déjà lues, pour les réponses de l'API.</summary>
internal static class RoleAffiliations
{
    /// <param name="assignments">Affectations actives d'un seul compte.</param>
    public static async Task<IReadOnlyList<(Guid InstitutionId, DateOnly? EndDate)>> OfAsync(
        IOrganizationModule organization, IReadOnlyCollection<RoleAssignment> assignments, CancellationToken ct)
    {
        var institutions = await InstitutionsAsync(organization, assignments, ct).ConfigureAwait(false);
        return Of(assignments, institutions);
    }

    /// <summary>Établissement des unités où un rôle de gestion est exercé.</summary>
    public static async Task<IReadOnlyDictionary<Guid, Guid>> InstitutionsAsync(
        IOrganizationModule organization, IReadOnlyCollection<RoleAssignment> assignments, CancellationToken ct)
    {
        var units = assignments
            .Where(a => ImplicitAffiliations.IsManagementRole(a.Role))
            .Select(a => a.ScopeUnitId)
            .OfType<Guid>()
            .Distinct()
            .ToArray();
        return units.Length == 0
            ? new Dictionary<Guid, Guid>()
            : await organization.GetInstitutionIdsAsync(units, ct).ConfigureAwait(false);
    }

    public static IReadOnlyList<(Guid InstitutionId, DateOnly? EndDate)> Of(
        IEnumerable<RoleAssignment> assignments, IReadOnlyDictionary<Guid, Guid> institutions) =>
        [.. ImplicitAffiliations.From(assignments
            .Where(a => ImplicitAffiliations.IsManagementRole(a.Role)
                && a.ScopeUnitId is { } unit && institutions.ContainsKey(unit))
            .Select(a => (institutions[a.ScopeUnitId!.Value], a.EndDate)))];

    public static AffiliationDto ToDto(
        (Guid InstitutionId, DateOnly? EndDate) link, IReadOnlyDictionary<Guid, string> names) => new(
        Id: null,
        link.InstitutionId,
        names.GetValueOrDefault(link.InstitutionId),
        ImplicitAffiliations.Status,
        ImplicitAffiliations.Source,
        link.EndDate);
}
