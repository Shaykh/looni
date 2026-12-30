using Pnmt.Infrastructure.Common.Identity;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Identity;

/// <summary>
/// Recopie vers le fournisseur d'identité (D3). Un échec lève : la file durable rejoue le message. La base a déjà
/// retiré les droits à l'API, sans attendre cette recopie.
/// </summary>
public static class SyncIdentityAccountHandler
{
    public static async Task Handle(
        SyncIdentityAccount command,
        IIdentityAccountStates accounts,
        IIdentityProvider identity,
        IdentitySyncMonitor monitor,
        CancellationToken ct)
    {
        await accounts.LockAsync(command.UserId, ct).ConfigureAwait(false);
        if (await accounts.FindAsync(command.UserId, ct).ConfigureAwait(false) is not { } account)
        {
            return;
        }

        // Les rôles d'abord : un compte n'est jamais activé avec des rôles périmés.
        Ensure(await identity.SetRolesAsync(account.ExternalId, account.Roles, ct).ConfigureAwait(false));
        Ensure(await identity.SetEnabledAsync(account.ExternalId, account.Enabled, ct).ConfigureAwait(false));
        if (!account.Enabled)
        {
            Ensure(await identity.EndSessionsAsync(account.ExternalId, ct).ConfigureAwait(false));
        }
        // Gardé tant que le compte est désactivé : la recopie qui le réactive l'enverra.
        else if (account.ActivationPending)
        {
            List<IdentityAction> actions = [IdentityAction.VerifyEmail, IdentityAction.UpdatePassword];
            if (account.Roles.Any(Role.RequiresSecondFactor))
            {
                actions.Add(IdentityAction.ConfigureTotp);
            }

            Ensure(await identity.SendActionsEmailAsync(account.ExternalId, actions, ct).ConfigureAwait(false));
            await accounts.ActivationSentAsync(command.UserId, ct).ConfigureAwait(false);
        }

        monitor.Completed(command.UserId);
    }

    private static void Ensure(Result result)
    {
        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Identity synchronization failed ({result.Error.Code}).");
        }
    }
}
