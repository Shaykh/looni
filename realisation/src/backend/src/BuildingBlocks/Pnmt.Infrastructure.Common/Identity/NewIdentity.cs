using Pnmt.SharedKernel;

namespace Pnmt.Infrastructure.Common.Identity;

/// <summary>Compte à créer chez le fournisseur d'identité ; désactivé à sa création.</summary>
/// <param name="Email">Courriel, qui sert d'identifiant de connexion.</param>
/// <param name="DisplayName">Nom affiché.</param>
public sealed record NewIdentity(string Email, string DisplayName)
{
    // Un message journalisé par mégarde ne doit révéler aucune donnée personnelle.
    public override string ToString() => nameof(NewIdentity);
}
