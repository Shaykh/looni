using Microsoft.AspNetCore.Authorization;
using Pnmt.Infrastructure.Common.Security;

namespace Pnmt.IntegrationTests.Platform;

/// <summary>Tient lieu de la politique de la Task 8 : seul le second facteur manque.</summary>
public sealed class SecondFactorHandler(ICurrentUser user) : AuthorizationHandler<SecondFactorRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, SecondFactorRequirement requirement)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (user.HasMfa)
        {
            context.Succeed(requirement);
        }
        else
        {
            context.Fail(new MfaRequiredFailureReason(this));
        }

        return Task.CompletedTask;
    }
}
