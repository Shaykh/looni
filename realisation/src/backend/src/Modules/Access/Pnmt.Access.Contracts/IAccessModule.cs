namespace Pnmt.Access.Contracts;

/// <summary>Lecture des comptes par les autres modules (DAT §5). Lit les données validées.</summary>
public interface IAccessModule
{
    /// <summary>Noms affichés par identifiant de profil ; un identifiant inconnu est absent du résultat.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetUserDisplayNamesAsync(
        IReadOnlyCollection<Guid> userIds, CancellationToken ct = default);
}
