using System.Security.Claims;

namespace Pnmt.Infrastructure.Common.Security;

/// <summary>Résout l'utilisateur d'un jeton dans la base, avant l'autorisation (DAT §12).</summary>
public interface ISubjectResolver
{
    /// <summary>
    /// Sujet du <c>sub</c> ; le profil est créé à la première connexion (RG-020). <c>null</c> si le jeton ne
    /// correspond à aucun profil (compte de service, courriel déjà porté par un autre compte) : aucun droit.
    /// </summary>
    Task<Subject?> ResolveAsync(ClaimsPrincipal principal, CancellationToken ct = default);
}
