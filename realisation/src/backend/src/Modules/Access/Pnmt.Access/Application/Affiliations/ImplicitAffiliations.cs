using Pnmt.Infrastructure.Common.Security;

namespace Pnmt.Access.Application.Affiliations;

/// <summary>
/// Affiliation implicite d'un rôle de gestion (RG-037) : calculée à chaque lecture, jamais enregistrée, sans
/// identifiant.
/// </summary>
public static class ImplicitAffiliations
{
    public const string Source = "role";

    /// <summary>Statut présenté : le contrat en exige un.</summary>
    public const string Status = "staff";

    private static readonly string[] ManagementRoles = [Role.InstitutionAdmin, Role.LibraryManager, Role.Validator];

    public static bool IsManagementRole(string role) => ManagementRoles.Contains(role, StringComparer.Ordinal);

    /// <summary>Une entrée par établissement, jusqu'à la plus tardive des fins de rôle ; sans fin si l'un n'en a pas.</summary>
    /// <param name="roles">Établissement et dernier jour de chaque affectation de gestion active.</param>
    public static IEnumerable<(Guid InstitutionId, DateOnly? EndDate)> From(
        IEnumerable<(Guid InstitutionId, DateOnly? EndDate)> roles) =>
        roles.GroupBy(role => role.InstitutionId)
            .Select(group => (
                group.Key,
                group.Any(role => role.EndDate is null) ? null : group.Max(role => role.EndDate)));
}
