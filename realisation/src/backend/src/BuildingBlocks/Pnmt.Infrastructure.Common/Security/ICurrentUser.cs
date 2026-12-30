namespace Pnmt.Infrastructure.Common.Security;

/// <summary>
/// Utilisateur courant : identité lue des claims du jeton (PNMT-CI-Securite.md §8), droits lus en base. Hors
/// requête HTTP (workers), aucun utilisateur.
/// </summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    /// <summary>Claim <c>sub</c> (Keycloak).</summary>
    string? Subject { get; }

    string? Email { get; }

    /// <summary>Rôles annoncés par le jeton. Ils n'accordent rien : voir <see cref="UsableRoles"/>.</summary>
    IReadOnlyCollection<string> Roles { get; }

    bool HasMfa { get; }

    /// <summary>Identifiant interne du profil ; absent sans profil.</summary>
    Guid? UserId { get; }

    /// <summary>Rôles affectés en base et exerçables avec ce niveau d'authentification (D2).</summary>
    IReadOnlyCollection<string> UsableRoles { get; }

    IReadOnlyCollection<SubjectAffiliation> Affiliations { get; }
}
