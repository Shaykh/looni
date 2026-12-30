using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Pnmt.Infrastructure.Common.Scheduling;
using Pnmt.SharedKernel;
using Wolverine;

namespace Pnmt.Access.Application.Jobs;

/// <summary>Traitement d'échéance des habilitations : une commande, et donc une transaction, par élément.</summary>
public abstract class ExpiryJob(
    IServiceScopeFactory scopes,
    IConfiguration configuration,
    IHostApplicationLifetime lifetime,
    TimeProvider clock,
    ILogger logger) : DailyJob(configuration, lifetime, clock, logger)
{
    public override string Schema => AccessModule.Name;

    protected Task<int> EachAsync(
        Func<IExpiryStore, Guid, CancellationToken, Task<IReadOnlyList<DailyJobItem>>> nextBatch,
        Func<IServiceProvider, DailyJobItem, CancellationToken, Task<bool>> process,
        CancellationToken ct) => ForEachAsync(
        async (after, token) =>
        {
            var scope = scopes.CreateAsyncScope();
            await using (scope.ConfigureAwait(false))
            {
                return await nextBatch(scope.ServiceProvider.GetRequiredService<IExpiryStore>(), after, token)
                    .ConfigureAwait(false);
            }
        },
        async (item, token) =>
        {
            var scope = scopes.CreateAsyncScope();
            await using (scope.ConfigureAwait(false))
            {
                return await process(scope.ServiceProvider, item, token).ConfigureAwait(false);
            }
        },
        ct);

    /// <summary>Commande sans effet sur les droits du compte : aucun cache à invalider.</summary>
    protected static async Task<bool> InvokeAsync(IServiceProvider services, object command, CancellationToken ct) =>
        (await services.GetRequiredService<IMessageBus>().InvokeAsync<Result>(command, ct).ConfigureAwait(false))
            .IsSuccess;

    /// <summary>Commande qui change les droits d'un compte : son cache est invalidé après la validation (D4).</summary>
    protected static async Task<bool> RunAccountAsync(IServiceProvider services, object command, CancellationToken ct) =>
        (await services.GetRequiredService<IAccountCommandRunner>().RunAsync(command, ct).ConfigureAwait(false))
            .IsSuccess;
}
