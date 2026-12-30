namespace Pnmt.Access.Application.Identity;

public interface IIdentityAccountStates
{
    /// <summary>
    /// Verrouille la recopie du compte jusqu'à la fin de la transaction : deux messages du même compte passent l'un
    /// après l'autre, et le dernier lit l'état le plus récent.
    /// </summary>
    Task LockAsync(Guid userId, CancellationToken ct);

    /// <summary>État lu en base ; <c>null</c> si le profil n'existe pas.</summary>
    Task<IdentityAccountState?> FindAsync(Guid userId, CancellationToken ct);

    /// <summary>Retire, avec la transaction en cours, le courriel d'activation envoyé.</summary>
    Task ActivationSentAsync(Guid userId, CancellationToken ct);
}
