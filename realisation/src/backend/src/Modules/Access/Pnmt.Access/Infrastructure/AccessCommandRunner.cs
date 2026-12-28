using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Pnmt.Access.Application.Subjects;
using Pnmt.Access.Application.Users;
using Pnmt.Infrastructure.Common.Identity;
using Pnmt.Infrastructure.Common.Persistence;
using Pnmt.SharedKernel;
using Wolverine;

namespace Pnmt.Access.Infrastructure;

/// <summary>
/// Appelle une commande des habilitations et fait ce que sa transaction ne couvre pas : unicité en 409,
/// invalidation des droits après la validation (D4), suppression du compte d'identité créé par une commande qui
/// échoue.
/// </summary>
public sealed partial class AccessCommandRunner(
    IMessageBus bus,
    ISubjectCache cache,
    IIdentityProvider identity,
    IServiceScopeFactory scopes,
    ILogger<AccessCommandRunner> logger)
{
    private static readonly TimeSpan CompensationTimeout = TimeSpan.FromSeconds(40);

    /// <param name="command">Commande du module.</param>
    /// <param name="externalId"><c>sub</c> du compte modifié, lu dans le résultat.</param>
    public async Task<Result<T>> RunAsync<T>(object command, Func<T, string> externalId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(externalId);

        var result = await UniqueViolation
            .GuardAsync(() => bus.InvokeAsync<Result<T>>(command, ct), AccessConstraints.Errors)
            .ConfigureAwait(false);
        if (result.IsSuccess)
        {
            await cache.InvalidateAsync(externalId(result.Value), CancellationToken.None).ConfigureAwait(false);
        }

        return result;
    }

    /// <summary>
    /// Comme <see cref="RunAsync{T}"/>, avec compensation : résultat en échec, exception (validation de la transaction
    /// comprise) ou annulation de la requête suppriment le compte d'identité que la commande a créé, et lui seul.
    /// </summary>
    public async Task<Result<CreatedAccount>> CreateAsync<TCommand>(TCommand command, CancellationToken ct)
        where TCommand : IProvisioningCommand
    {
        ArgumentNullException.ThrowIfNull(command);

        Result<CreatedAccount> result;
        try
        {
            result = await RunAsync<CreatedAccount>(command, account => account.ExternalId, ct).ConfigureAwait(false);
        }
        catch
        {
            await CompensateAsync(command.Provisioning).ConfigureAwait(false);
            throw;
        }

        if (result.IsFailure)
        {
            await CompensateAsync(command.Provisioning).ConfigureAwait(false);
        }

        return result;
    }

    private async Task CompensateAsync(IdentityProvisioning provisioning)
    {
        if (provisioning.ExternalId is not { } externalId)
        {
            return;
        }

        using var deadline = new CancellationTokenSource(CompensationTimeout);
        if (await IsCommittedAsync(externalId, deadline.Token).ConfigureAwait(false))
        {
            // L'erreur est survenue après la validation : le compte est à sa place.
            await cache.InvalidateAsync(externalId, CancellationToken.None).ConfigureAwait(false);
            return;
        }

        try
        {
            var deleted = await identity.DeleteUserAsync(externalId, deadline.Token).ConfigureAwait(false);
            if (deleted.IsFailure)
            {
                LogOrphan(logger, null, externalId);
            }
        }
        catch (Exception exception)
        {
            // L'erreur d'origine ne doit pas être masquée.
            LogOrphan(logger, exception, externalId);
        }
    }

    // Base illisible : la suppression est tentée, le profil n'ayant très probablement pas été enregistré.
    private async Task<bool> IsCommittedAsync(string externalId, CancellationToken ct)
    {
        try
        {
            var scope = scopes.CreateAsyncScope();
            await using (scope.ConfigureAwait(false))
            {
                return await scope.ServiceProvider.GetRequiredService<AccessDbContext>().Users
                    .AnyAsync(u => u.ExternalId == externalId, ct)
                    .ConfigureAwait(false);
            }
        }
        catch (Exception exception)
        {
            LogStateUnknown(logger, exception, externalId);
            return false;
        }
    }

    [LoggerMessage(
        Level = LogLevel.Critical,
        Message = "Orphan identity account {ExternalId}: it is disabled and has no profile; delete it in the identity "
            + "provider console, then create the account again")]
    private static partial void LogOrphan(ILogger logger, Exception? exception, string externalId);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Could not check whether identity account {ExternalId} has a profile")]
    private static partial void LogStateUnknown(ILogger logger, Exception exception, string externalId);
}
