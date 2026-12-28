using Pnmt.Access.Application.Identity;
using Pnmt.Access.Application.Users;
using Pnmt.Access.Contracts.IntegrationEvents;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Jobs;

public static class RevokeExpiredAssignmentHandler
{
    private const string Expired = "expired";

    public static async Task<Result<ExpiredAccount>> Handle(
        RevokeExpiredAssignmentCommand command,
        IExpiryStore store,
        IUserAccounts accounts,
        IIntegrationEventPublisher events,
        IIdentitySync sync,
        IAuditContext audit,
        TimeProvider clock,
        CancellationToken ct)
    {
        audit.SetResource("role-assignment", command.AssignmentId);
        await accounts.LockNationalAdminsAsync(ct).ConfigureAwait(false);

        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var assignment = await store.FindAssignmentAsync(command.AssignmentId, ct).ConfigureAwait(false);
        if (assignment is null || assignment.RevokedAt is not null || assignment.IsActiveOn(today))
        {
            return new ExpiredAccount(null);
        }

        var user = await accounts.FindAsync(assignment.UserId, ct).ConfigureAwait(false);
        audit.SetScope(assignment.ScopeUnitId);
        audit.SetBefore(new { userId = assignment.UserId, assignment.Role, assignment.ScopeUnitId, assignment.EndDate });
        assignment.Revoke(now);
        await events.PublishAsync(
            new RoleRevokedV1(assignment.Id, assignment.UserId, assignment.Role, Expired, assignment.EndDate),
            assignment.ScopeUnitId,
            ct)
            .ConfigureAwait(false);
        await sync.RequestAsync(assignment.UserId).ConfigureAwait(false);

        return new ExpiredAccount(user?.ExternalId);
    }
}
