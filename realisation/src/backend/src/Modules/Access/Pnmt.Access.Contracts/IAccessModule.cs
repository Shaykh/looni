namespace Pnmt.Access.Contracts;

/// <summary>Lecture des comptes par les autres modules (DAT §5). Lit les données validées.</summary>
public interface IAccessModule
{
    /// <summary>Noms affichés par identifiant de profil ; un identifiant inconnu est absent du résultat.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetUserDisplayNamesAsync(
        IReadOnlyCollection<Guid> userIds, CancellationToken ct = default);

    /// <summary>Adresse et préférence d'un compte, quel que soit son statut ; <c>null</c> s'il n'existe pas.</summary>
    Task<AccountContact?> GetContactAsync(Guid userId, CancellationToken ct = default);

    /// <summary>
    /// Administrateurs de l'établissement : affectation <c>institution-admin</c> active, sur un compte utilisable.
    /// </summary>
    Task<IReadOnlyList<Guid>> GetInstitutionAdminIdsAsync(Guid institutionId, CancellationToken ct = default);

    /// <summary>Décision d'une demande d'affiliation ; <c>null</c> si elle n'existe pas ou attend encore.</summary>
    Task<AffiliationDecision?> GetAffiliationDecisionAsync(Guid requestId, CancellationToken ct = default);
}
