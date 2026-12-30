using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Pnmt.Access.Application.Jobs;

/// <summary>Échéances des affiliations et préavis à 30 jours (RG-038).</summary>
public sealed class AffiliationDeadlinesJob(
    IServiceScopeFactory scopes,
    IConfiguration configuration,
    IHostApplicationLifetime lifetime,
    TimeProvider clock,
    ILogger<AffiliationDeadlinesJob> logger) : ExpiryJob(scopes, configuration, lifetime, clock, logger)
{
    public override string Name => "affiliation-deadlines";

    protected override async Task<int> RunAsync(DateOnly today, CancellationToken ct)
    {
        var failures = await EachAsync(
            (store, after, token) => store.AffiliationsToExpireAsync(today, after, token),
            (services, item, token) => InvokeAsync(services, new ExpireAffiliationCommand(item.Id, item.OwnerId), token),
            ct).ConfigureAwait(false);
        return failures + await EachAsync(
            (store, after, token) => store.AffiliationsToNotifyAsync(today, after, token),
            (services, item, token) =>
                InvokeAsync(services, new NotifyAffiliationExpiryCommand(item.Id, item.OwnerId), token),
            ct).ConfigureAwait(false);
    }
}
