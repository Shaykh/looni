namespace Pnmt.Access.Application.Subjects;

/// <summary>
/// Invalidation du cache des droits (D4). À appeler par tout cas d'usage qui change un compte, une affectation ou
/// une affiliation, <b>après</b> la validation de sa transaction.
/// </summary>
public interface ISubjectCache
{
    /// <summary>
    /// Effet en général immédiat sur cette instance et sur Valkey, les autres instances suivant en 10 s au plus. Ce
    /// n'est pas garanti : une lecture commencée avant le changement peut remettre l'ancien droit en cache. La garantie
    /// est de 60 s au plus. Ne lève pas si Valkey est injoignable : l'entrée y expire d'elle-même en 50 s au plus.
    /// </summary>
    /// <param name="externalId"><c>sub</c> du compte (<c>user_profile.external_id</c>).</param>
    Task InvalidateAsync(string externalId, CancellationToken ct = default);
}
