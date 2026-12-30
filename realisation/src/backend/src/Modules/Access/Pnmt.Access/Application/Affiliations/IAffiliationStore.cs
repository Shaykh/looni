using Pnmt.Access.Domain.Affiliations;
using Pnmt.Access.Domain.Users;

namespace Pnmt.Access.Application.Affiliations;

/// <summary>Affiliations et demandes modifiées par les commandes, dans leur transaction.</summary>
public interface IAffiliationStore
{
    /// <summary>
    /// Retient <paramref name="authenticatedAt"/> comme dernière authentification du compte si elle est plus récente.
    /// La ligne reste verrouillée jusqu'à la fin de la transaction : une seule des requêtes simultanées obtient vrai.
    /// </summary>
    Task<bool> ClaimAuthenticationAsync(Guid userId, DateTimeOffset authenticatedAt, CancellationToken ct);

    Task<UserProfile?> FindUserAsync(Guid userId, CancellationToken ct);

    /// <summary>Affiliations du compte à cet établissement, révoquées comprises.</summary>
    Task<IReadOnlyList<Affiliation>> ForInstitutionAsync(Guid userId, Guid institutionId, CancellationToken ct);

    /// <summary>Affiliation non révoquée de ce compte ; <c>null</c> sinon.</summary>
    Task<Affiliation?> FindAsync(Guid userId, Guid affiliationId, CancellationToken ct);

    /// <summary>Sérialise les décisions sur une demande, jusqu'à la fin de la transaction. À prendre avant la lecture.</summary>
    Task LockRequestAsync(Guid requestId, CancellationToken ct);

    /// <summary>
    /// Verrou des affiliations d'un compte, jusqu'à la fin de la transaction, à prendre avant de les lire
    /// (RG-035) : la connexion et un administrateur écrivent l'une après l'autre.
    /// </summary>
    Task LockAccountAffiliationsAsync(Guid userId, CancellationToken ct);

    Task<AffiliationRequest?> FindRequestAsync(Guid requestId, CancellationToken ct);

    Task<bool> HasPendingRequestAsync(Guid userId, Guid institutionId, CancellationToken ct);

    void Add(Affiliation affiliation);

    void Add(AffiliationRequest request);
}
