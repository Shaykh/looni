using FluentValidation;
using Pnmt.Access.Application.Users;
using Pnmt.Access.Domain;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Roles;

/// <summary>Tout ou rien : un seul refus et aucune affectation n'est confirmée (RG-018, RG-025).</summary>
public static class ConfirmRoleAssignmentsHandler
{
    public static async Task<Result<ConfirmedAssignments>> Handle(
        ConfirmRoleAssignmentsCommand command,
        IUserAccounts accounts,
        ICurrentUser user,
        IScopeGuard scope,
        IAuditContext audit,
        TimeProvider clock,
        CancellationToken ct)
    {
        var ids = command.AssignmentIds.Distinct().ToArray();
        var now = clock.GetUtcNow();
        var found = await accounts
            .ActiveAssignmentsByIdAsync(ids, DateOnly.FromDateTime(now.UtcDateTime), ct).ConfigureAwait(false);

        if (found.Any(a => a.UserId == user.UserId))
        {
            return AccessErrors.SelfChangeForbidden;
        }

        var national = ActorRights.IsNational(user);
        if (found.Count < ids.Length)
        {
            // Hors national-admin, une affectation inconnue répond comme une affectation hors portée.
            return national
                ? AccessErrors.Invalid("assignmentIds", "Affectation inconnue ou révoquée.")
                : ScopeErrors.OutOfScope;
        }

        foreach (var assignment in found)
        {
            if (!await ActorRights.CoversAsync(user, scope, assignment.ScopeUnitId, ct).ConfigureAwait(false))
            {
                return ScopeErrors.OutOfScope;
            }
        }

        if (found.Any(a => !RoleRules.CanManage(national, a.Role)))
        {
            return AccessErrors.RoleNotAssignable;
        }

        foreach (var assignment in found)
        {
            assignment.Confirm(now);
        }

        var scopes = found.Select(a => a.ScopeUnitId).Distinct().ToArray();
        audit.SetScope(scopes.Length == 1 ? scopes[0] : null);
        audit.SetAfter(new { assignmentIds = ids });
        return new ConfirmedAssignments(ids.Length);
    }
}
