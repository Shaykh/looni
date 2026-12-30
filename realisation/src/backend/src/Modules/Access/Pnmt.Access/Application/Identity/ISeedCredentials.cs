using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Identity;

/// <summary>
/// Mot de passe d'un compte de démonstration, posé par la seule commande <c>--seed-demo</c>. Le second facteur n'est
/// pas concerné : il s'enrôle à la première connexion.
/// </summary>
public interface ISeedCredentials
{
    /// <summary>Vrai si le compte a déjà un mot de passe : il n'est alors jamais remplacé.</summary>
    Task<Result<bool>> HasPasswordAsync(string externalId, CancellationToken ct = default);

    /// <summary>
    /// Tient le courriel pour vérifié et pose un mot de passe définitif, soumis à la politique du fournisseur
    /// d'identité.
    /// </summary>
    Task<Result> SetPasswordAsync(string externalId, string password, CancellationToken ct = default);
}
