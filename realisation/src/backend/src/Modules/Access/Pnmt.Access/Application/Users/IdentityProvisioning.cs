using Pnmt.Infrastructure.Common.Identity;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Users;

/// <summary>
/// Compte créé chez le fournisseur d'identité par une commande, gardé hors de sa transaction : l'appelant le
/// supprime si la commande échoue, y compris à la validation.
/// </summary>
public sealed class IdentityProvisioning
{
    public string? ExternalId { get; private set; }

    /// <summary>
    /// Crée le compte. L'annulation de la requête n'interrompt pas l'appel (l'identifiant serait perdu) ; elle est
    /// observée juste après.
    /// </summary>
    public async Task<Result<string>> CreateAsync(IIdentityProvider identity, NewIdentity account, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ct.ThrowIfCancellationRequested();

        var created = await identity.CreateUserAsync(account, CancellationToken.None).ConfigureAwait(false);
        if (created.IsSuccess)
        {
            ExternalId = created.Value;
            ct.ThrowIfCancellationRequested();
        }

        return created;
    }
}
