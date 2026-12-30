using Pnmt.Access.Application.Affiliations;
using Pnmt.Access.Contracts.IntegrationEvents;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Jobs;

public static class ExpireAffiliationHandler
{
    public static async Task<Result> Handle(
        ExpireAffiliationCommand command,
        IAffiliationStore store,
        IIntegrationEventPublisher events,
        IAuditContext audit,
        TimeProvider clock,
        CancellationToken ct)
    {
        audit.SetResource("affiliation", command.AffiliationId);

        // Avant la lecture : une connexion peut renouveler au même moment (RG-035).
        await store.LockAccountAffiliationsAsync(command.UserId, ct).ConfigureAwait(false);

        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var affiliation = await store.FindAsync(command.UserId, command.AffiliationId, ct).ConfigureAwait(false);
        if (affiliation?.EndDate is not { } end || end >= today || affiliation.ExpiryPublishedFor == end)
        {
            return Result.Success();
        }

        affiliation.MarkExpiryPublished(end);
        audit.SetScope(affiliation.InstitutionId);
        audit.SetAfter(new { userId = affiliation.UserId, affiliation.InstitutionId, endDate = end });
        await events.PublishAsync(
            new AffiliationChangedV1(
                affiliation.UserId,
                affiliation.InstitutionId,
                AffiliationCodes.Expired,
                AffiliationCodes.Of(affiliation.Source)),
            affiliation.InstitutionId,
            ct).ConfigureAwait(false);

        return Result.Success();
    }
}
