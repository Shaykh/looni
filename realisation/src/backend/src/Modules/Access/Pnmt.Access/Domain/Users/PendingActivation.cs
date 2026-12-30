namespace Pnmt.Access.Domain.Users;

/// <summary>
/// Courriel d'activation dû à un compte créé par un administrateur, gardé jusqu'à son envoi. Ligne à part : son
/// retrait ne change pas la version (ETag) du compte.
/// </summary>
public sealed class PendingActivation(Guid userId)
{
    public Guid UserId { get; private set; } = userId;
}
