namespace Pnmt.Access.Application.Identity;

/// <summary>État d'un compte tel que le fournisseur d'identité doit le refléter.</summary>
/// <param name="ActivationPending">Le courriel d'activation reste à envoyer.</param>
public sealed record IdentityAccountState(
    string ExternalId, bool Enabled, IReadOnlyList<string> Roles, bool ActivationPending);
