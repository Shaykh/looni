using Pnmt.Access.Application.Users;
using Pnmt.Access.Contracts.IntegrationEvents;
using Pnmt.Access.Domain;
using Pnmt.Access.Domain.Affiliations;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.Organization.Contracts;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Affiliations;

public static class UpdateAffiliationHandler
{
    public static async Task<Result<UpdatedAffiliation>> Handle(
        UpdateAffiliationCommand command,
        IAffiliationStore store,
        IOrganizationModule organization,
        IScopeGuard scope,
        ICurrentUser user,
        IIntegrationEventPublisher events,
        IAuditContext audit,
        TimeProvider clock,
        CancellationToken ct)
    {
        audit.SetResource("affiliation", command.AffiliationId);

        await store.LockAccountAffiliationsAsync(command.UserId, ct).ConfigureAwait(false);
        var affiliation = await store.FindAsync(command.UserId, command.AffiliationId, ct).ConfigureAwait(false);
        if (affiliation is null)
        {
            return AccessErrors.AffiliationNotFound;
        }

        audit.SetScope(affiliation.InstitutionId);

        // RG-035 : nul ne modifie ni ne révoque sa propre affiliation, national-admin compris.
        if (user.UserId == command.UserId)
        {
            return AccessErrors.SelfChangeForbidden;
        }

        var inScope = await scope.CheckAsync(affiliation.InstitutionId, ct).ConfigureAwait(false);
        if (inScope.IsFailure)
        {
            return inScope.Error;
        }

        var account = await store.FindUserAsync(command.UserId, ct).ConfigureAwait(false);
        audit.SetBefore(State(affiliation));
        var changed = affiliation.Change(
            command.Status is { } status ? AffiliationCodes.ToStatus(status) : null, command.EndDate);
        var change = changed ? AffiliationCodes.Updated : null;
        if (command.Revoked == true)
        {
            affiliation.Revoke(clock.GetUtcNow());
            change = AffiliationCodes.Revoked;
        }

        audit.SetAfter(new { affiliation = State(affiliation), command.Reason });
        var source = AffiliationCodes.Of(affiliation.Source);
        if (change is not null)
        {
            await events.PublishAsync(
                new AffiliationChangedV1(affiliation.UserId, affiliation.InstitutionId, change, source),
                affiliation.InstitutionId,
                ct).ConfigureAwait(false);
        }

        var names = await organization.GetUnitNamesAsync([affiliation.InstitutionId], ct).ConfigureAwait(false);
        return new UpdatedAffiliation(
            account!.ExternalId,
            new AffiliationDto(
                affiliation.Id,
                affiliation.InstitutionId,
                names.GetValueOrDefault(affiliation.InstitutionId),
                AffiliationCodes.Of(affiliation.Status),
                source,
                affiliation.EndDate));
    }

    private static object State(Affiliation affiliation) => new
    {
        userId = affiliation.UserId,
        status = AffiliationCodes.Of(affiliation.Status),
        affiliation.EndDate,
        revoked = affiliation.RevokedAt is not null,
    };
}
