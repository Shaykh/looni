using Pnmt.Access.Contracts.IntegrationEvents;
using Pnmt.Access.Domain;
using Pnmt.Access.Domain.Affiliations;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Affiliations;

public static class DecideAffiliationRequestHandler
{
    public static async Task<Result<DecidedAffiliation>> Handle(
        DecideAffiliationRequestCommand command,
        IAffiliationStore store,
        ICurrentUser user,
        IScopeGuard scope,
        IIntegrationEventPublisher events,
        IAuditContext audit,
        TimeProvider clock,
        CancellationToken ct)
    {
        audit.SetResource("affiliation-request", command.RequestId);

        // Le verrou précède la lecture : deux décisions simultanées, une seule passe.
        await store.LockRequestAsync(command.RequestId, ct).ConfigureAwait(false);
        var request = await store.FindRequestAsync(command.RequestId, ct).ConfigureAwait(false);
        if (request is null)
        {
            return AccessErrors.AffiliationRequestNotFound;
        }

        audit.SetScope(request.InstitutionId);

        // RG-035 : nul ne traite sa propre demande.
        if (request.UserId == user.UserId)
        {
            return AccessErrors.SelfChangeForbidden;
        }

        var inScope = await scope.CheckAsync(request.InstitutionId, ct).ConfigureAwait(false);
        if (inScope.IsFailure)
        {
            return inScope.Error;
        }

        if (request.Status != AffiliationRequestStatus.Pending)
        {
            return AccessErrors.AffiliationRequestAlreadyDecided;
        }

        // Ordre des verrous : la demande, puis le compte, avant la lecture de ses affiliations.
        await store.LockAccountAffiliationsAsync(request.UserId, ct).ConfigureAwait(false);
        var account = await store.FindUserAsync(request.UserId, ct).ConfigureAwait(false);
        var now = clock.GetUtcNow();
        audit.SetBefore(new { status = AffiliationCodes.Of(request.Status) });
        var approved = string.Equals(command.Decision, AffiliationCodes.Approve, StringComparison.Ordinal);
        if (approved)
        {
            request.Approve(user.UserId!.Value, command.EndDate!.Value, command.Reason, now);
            await GrantAsync(request, store, events, DateOnly.FromDateTime(now.UtcDateTime), ct).ConfigureAwait(false);
        }
        else
        {
            request.Reject(user.UserId!.Value, command.Reason!, now);
        }

        var decision = AffiliationCodes.Of(request.Status);

        // Le motif reste dans la demande : ni événement, ni journal.
        audit.SetAfter(new { status = decision, request.UserId, request.InstitutionId, request.EndDate });
        await events.PublishAsync(
            new AffiliationRequestDecidedV1(request.Id, request.UserId, request.InstitutionId, decision),
            request.InstitutionId,
            ct).ConfigureAwait(false);

        return new DecidedAffiliation(account!.ExternalId, request.Id);
    }

    // Une affiliation manuelle encore en place est prolongée plutôt que doublée.
    private static async Task GrantAsync(
        AffiliationRequest request,
        IAffiliationStore store,
        IIntegrationEventPublisher events,
        DateOnly today,
        CancellationToken ct)
    {
        var existing = await store.ForInstitutionAsync(request.UserId, request.InstitutionId, ct).ConfigureAwait(false);
        var manual = existing.FirstOrDefault(a => a.Source == AffiliationSource.Manual && a.RevokedAt is null);
        if (manual is null)
        {
            store.Add(Affiliation.Create(
                request.UserId,
                request.InstitutionId,
                request.AffiliationStatus,
                AffiliationSource.Manual,
                today,
                request.EndDate));
        }
        else
        {
            manual.Change(request.AffiliationStatus, request.EndDate);
        }

        await events.PublishAsync(
            new AffiliationChangedV1(request.UserId, request.InstitutionId, AffiliationCodes.Granted, AffiliationCodes.Manual),
            request.InstitutionId,
            ct).ConfigureAwait(false);
    }
}
