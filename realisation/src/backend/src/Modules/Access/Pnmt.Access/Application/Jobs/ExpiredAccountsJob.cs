using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Pnmt.Access.Application.Jobs;

/// <summary>Comptes et affectations échus, préavis des prestataires (RG-023).</summary>
public sealed class ExpiredAccountsJob(
    IServiceScopeFactory scopes,
    IConfiguration configuration,
    IHostApplicationLifetime lifetime,
    TimeProvider clock,
    ILogger<ExpiredAccountsJob> logger) : ExpiryJob(scopes, configuration, lifetime, clock, logger)
{
    public override string Name => "expired-accounts";

    protected override async Task<int> RunAsync(DateOnly today, CancellationToken ct)
    {
        var failures = await EachAsync(
            (store, after, token) => store.ProvidersToDisableAsync(today, after, token),
            (services, item, token) => RunAccountAsync(services, new DisableExpiredProviderCommand(item.Id), token),
            ct).ConfigureAwait(false);
        failures += await EachAsync(
            (store, after, token) => store.AccountsToSyncAsync(today, after, token),
            (services, item, token) => RunAccountAsync(services, new SyncExpiredAccountCommand(item.Id), token),
            ct).ConfigureAwait(false);
        failures += await EachAsync(
            (store, after, token) => store.ProvidersToNotifyAsync(today, after, token),
            (services, item, token) => RunAccountAsync(services, new NotifyProviderExpiryCommand(item.Id), token),
            ct).ConfigureAwait(false);
        return failures + await EachAsync(
            (store, after, token) => store.AssignmentsToRevokeAsync(today, after, token),
            (services, item, token) => RunAccountAsync(services, new RevokeExpiredAssignmentCommand(item.Id), token),
            ct).ConfigureAwait(false);
    }
}
