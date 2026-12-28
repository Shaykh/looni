using Pnmt.SharedKernel;

namespace Pnmt.Infrastructure.Common.Identity;

/// <summary>
/// Administration des comptes chez le fournisseur d'identité. Aucune transaction ne la couvre : l'appelant compense.
/// Un fournisseur injoignable ou en erreur donne <c>identity.unavailable</c>.
/// </summary>
public interface IIdentityProvider
{
    /// <summary>
    /// Crée un compte désactivé, sans rôle ni mot de passe. Jamais retenté automatiquement. Un courriel déjà connu
    /// donne <c>user.duplicate-email</c> : le compte existant n'est ni repris ni modifié.
    /// </summary>
    /// <returns>Identifiant du compte (<c>sub</c>).</returns>
    Task<Result<string>> CreateUserAsync(NewIdentity identity, CancellationToken ct = default);

    /// <summary>Supprime un compte ; un compte absent est un succès.</summary>
    Task<Result> DeleteUserAsync(string externalId, CancellationToken ct = default);

    Task<Result> SetEnabledAsync(string externalId, bool enabled, CancellationToken ct = default);

    /// <summary>Aligne les rôles applicatifs du compte sur <paramref name="roles"/> : ajoute et retire.</summary>
    Task<Result> SetRolesAsync(string externalId, IReadOnlyCollection<string> roles, CancellationToken ct = default);

    Task<Result> SendActionsEmailAsync(
        string externalId, IReadOnlyCollection<IdentityAction> actions, CancellationToken ct = default);

    Task<Result> EndSessionsAsync(string externalId, CancellationToken ct = default);
}
