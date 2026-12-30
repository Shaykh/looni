using Pnmt.Access.Domain.Roles;
using Pnmt.Access.Domain.Users;

namespace Pnmt.Access.Application.Users;

/// <summary>Comptes et affectations modifiés par les commandes, dans leur transaction.</summary>
public interface IUserAccounts
{
    /// <summary>
    /// Sérialise, jusqu'à la fin de la transaction, tout ce qui peut réduire le nombre d'administrateurs nationaux
    /// (RG-027). À prendre avant toute lecture.
    /// </summary>
    Task LockNationalAdminsAsync(CancellationToken ct);

    Task<UserProfile?> FindAsync(Guid userId, CancellationToken ct);

    Task<UserProfile?> FindByEmailAsync(string email, CancellationToken ct);

    Task<bool> EmailExistsAsync(string email, CancellationToken ct);

    /// <summary>Affectations non révoquées et non échues d'un compte.</summary>
    Task<IReadOnlyList<RoleAssignment>> ActiveAssignmentsAsync(Guid userId, DateOnly today, CancellationToken ct);

    /// <summary>Affectations non révoquées et non échues parmi les identifiants donnés.</summary>
    Task<IReadOnlyList<RoleAssignment>> ActiveAssignmentsByIdAsync(
        IReadOnlyCollection<Guid> assignmentIds, DateOnly today, CancellationToken ct);

    /// <summary>Vrai si le compte porte déjà ce rôle sur cette portée, affectation échue comprise.</summary>
    Task<bool> IsAssignedAsync(Guid userId, string role, Guid? scopeUnitId, CancellationToken ct);

    /// <summary>
    /// Vrai si le compte est prestataire (RG-023) : affectation <c>digitization-provider</c> en cours, ou échue
    /// (révoquée ou non pour échéance) sans que la date de fin du compte ait été retirée depuis.
    /// </summary>
    Task<bool> IsProviderAsync(Guid userId, CancellationToken ct);

    /// <summary>
    /// Comptes autres que <paramref name="exceptUserId"/> qui resteront administrateurs nationaux sans échéance :
    /// actifs, déjà connectés avec leur second facteur, sans date de fin, avec une affectation sans date de fin.
    /// </summary>
    Task<int> CountPermanentNationalAdminsAsync(Guid exceptUserId, CancellationToken ct);

    /// <summary>Vrai si une affectation <c>national-admin</c> non révoquée existe.</summary>
    Task<bool> AnyNationalAdminAsync(CancellationToken ct);

    void Add(UserProfile user);

    void Add(RoleAssignment assignment);

    /// <summary>Retient que le courriel d'activation du compte reste à envoyer.</summary>
    void RequireActivation(Guid userId);
}
