using Pnmt.Access.Domain;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Infrastructure;

/// <summary>
/// Noms des contraintes d'unicité du schéma, et erreur de chacune : à passer à
/// <c>UniqueViolation.GuardAsync</c> autour de l'appel du bus.
/// </summary>
public static class AccessConstraints
{
    public const string Email = "ux_user_profile_email";

    /// <summary>Sans code d'erreur : seule la première connexion la rencontre, et la traite.</summary>
    public const string ExternalId = "ux_user_profile_external_id";

    public const string ActiveRoleAssignment = "ux_role_assignment_active";
    public const string PendingAffiliationRequest = "ux_affiliation_request_pending";

    public static IReadOnlyDictionary<string, Error> Errors { get; } = new Dictionary<string, Error>(StringComparer.Ordinal)
    {
        [Email] = AccessErrors.DuplicateEmail,
        [ActiveRoleAssignment] = AccessErrors.RoleAlreadyAssigned,
        [PendingAffiliationRequest] = AccessErrors.AffiliationRequestPending,
    };
}
