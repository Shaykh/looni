using Pnmt.Access.Application.Affiliations;
using Pnmt.Access.Contracts.IntegrationEvents;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Jobs;

public static class NotifyAffiliationExpiryHandler
{
    public static async Task<Result> Handle(
        NotifyAffiliationExpiryCommand command,
        IAffiliationStore store,
        IIntegrationEventPublisher events,
        IAuditContext audit,
        TimeProvider clock,
        CancellationToken ct)
    {
        audit.SetResource("affiliation", command.AffiliationId);
        await store.LockAccountAffiliationsAsync(command.UserId, ct).ConfigureAwait(false);

        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var affiliation = await store.FindAsync(command.UserId, command.AffiliationId, ct).ConfigureAwait(false);
        if (affiliation?.EndDate is not { } end
            || end < today
            || end > today.AddDays(ExpiryRules.NoticeDays)
            || affiliation.ExpiryNoticeEndDates.Contains(end))
        {
            return Result.Success();
        }

        affiliation.MarkExpiryNotified(end);
        audit.SetScope(affiliation.InstitutionId);
        audit.SetAfter(new { userId = affiliation.UserId, affiliation.InstitutionId, endDate = end });
        await events.PublishAsync(
            new AffiliationExpiringV1(affiliation.Id, affiliation.UserId, affiliation.InstitutionId, end),
            affiliation.InstitutionId,
            ct).ConfigureAwait(false);

        return Result.Success();
    }
}
