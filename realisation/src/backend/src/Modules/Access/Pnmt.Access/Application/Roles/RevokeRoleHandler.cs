using Pnmt.Access.Application.Identity;
using Pnmt.Access.Application.Users;
using Pnmt.Access.Contracts.IntegrationEvents;
using Pnmt.Access.Domain;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Roles;

public static class RevokeRoleHandler
{
    private const string Manual = "manual";

    public static async Task<Result<RevokedRole>> Handle(
        RevokeRoleCommand command,
        IUserAccounts accounts,
        IUserDirectory directory,
        ICurrentUser user,
        IScopeGuard scope,
        IIntegrationEventPublisher events,
        IIdentitySync sync,
        IAuditContext audit,
        TimeProvider clock,
        CancellationToken ct)
    {
        audit.SetResource("role-assignment", command.AssignmentId);

        // RG-018.
        if (user.UserId == command.UserId)
        {
            return AccessErrors.SelfChangeForbidden;
        }

        // RG-027 : le verrou précède toute lecture de l'état à compter.
        await accounts.LockNationalAdminsAsync(ct).ConfigureAwait(false);

        var target = await directory.IsVisibleAsync(command.UserId, ct).ConfigureAwait(false)
            ? await accounts.FindAsync(command.UserId, ct).ConfigureAwait(false)
            : null;
        if (target is null)
        {
            return AccessErrors.UserNotFound;
        }

        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var assignments = await accounts.ActiveAssignmentsAsync(target.Id, today, ct).ConfigureAwait(false);
        var assignment = assignments.FirstOrDefault(a => a.Id == command.AssignmentId);
        if (assignment is null
            || !await ActorRights.CoversAsync(user, scope, assignment.ScopeUnitId, ct).ConfigureAwait(false))
        {
            return AccessErrors.RoleAssignmentNotFound;
        }

        audit.SetScope(assignment.ScopeUnitId);
        if (!RoleRules.CanManage(ActorRights.IsNational(user), assignment.Role))
        {
            return AccessErrors.RoleNotAssignable;
        }

        if (string.Equals(assignment.Role, Pnmt.Infrastructure.Common.Security.Role.NationalAdmin, StringComparison.Ordinal)
            && target.IsUsableOn(today)
            // Un compte jamais connecté avec son second facteur n'est pas compté : le retirer ne réduit pas le nombre.
            && target.MfaLoginAt is not null
            && await accounts.CountPermanentNationalAdminsAsync(target.Id, ct).ConfigureAwait(false) < 2)
        {
            return AccessErrors.LastNationalAdmins;
        }

        audit.SetBefore(new { userId = target.Id, assignment.Role, assignment.ScopeUnitId, assignment.EndDate });
        assignment.Revoke(now);
        await events.PublishAsync(
            new RoleRevokedV1(assignment.Id, target.Id, assignment.Role, Manual), assignment.ScopeUnitId, ct)
            .ConfigureAwait(false);
        await sync.RequestAsync(target.Id).ConfigureAwait(false);

        return new RevokedRole(target.ExternalId);
    }
}
