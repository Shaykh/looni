using Pnmt.Access.Application.Jobs;
using Pnmt.Access.Application.Subjects;
using Pnmt.SharedKernel;
using Wolverine;

namespace Pnmt.Access.Infrastructure;

/// <inheritdoc cref="IAccountCommandRunner"/>
public sealed class AccountCommandRunner(IMessageBus bus, ISubjectCache cache) : IAccountCommandRunner
{
    public async Task<Result> RunAsync(object command, CancellationToken ct)
    {
        var result = await bus.InvokeAsync<Result<ExpiredAccount>>(command, ct).ConfigureAwait(false);
        if (result.IsFailure)
        {
            return result.Error;
        }

        // Sans sujet, aucun droit n'a changé : rien à invalider. Après la validation, donc (D4).
        if (result.Value.ExternalId is { } externalId)
        {
            await cache.InvalidateAsync(externalId, CancellationToken.None).ConfigureAwait(false);
        }

        return Result.Success();
    }
}
