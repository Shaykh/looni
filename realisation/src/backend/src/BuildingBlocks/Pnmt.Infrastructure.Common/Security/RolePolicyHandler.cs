using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;

namespace Pnmt.Infrastructure.Common.Security;

/// <summary>
/// Décide d'après les affectations lues en base, jamais d'après les rôles du jeton. Refus
/// <c>auth.mfa-required</c> si un rôle admis et réellement affecté n'est bloqué que par l'absence de second
/// facteur, <c>access.denied</c> sinon.
/// </summary>
public sealed class RolePolicyHandler(IHttpContextAccessor httpContextAccessor, ICurrentUser currentUser)
    : AuthorizationHandler<RolePolicyRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, RolePolicyRequirement requirement)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(requirement);

        if (currentUser.UsableRoles.Any(role => requirement.Roles.Contains(role, StringComparer.Ordinal)))
        {
            context.Succeed(requirement);
        }
        else if (httpContextAccessor.HttpContext?.Features.Get<Subject>() is { } subject
            && subject.Assignments.Any(assignment => requirement.Roles.Contains(assignment.Role, StringComparer.Ordinal)))
        {
            // Affecté et admis, mais non utilisable : seul le second facteur manque.
            context.Fail(new MfaRequiredFailureReason(this));
        }

        return Task.CompletedTask;
    }
}
