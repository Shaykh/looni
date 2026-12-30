using Microsoft.AspNetCore.Http;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.Organization.Contracts;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Infrastructure;

/// <inheritdoc cref="IScopeGuard"/>
public sealed class ScopeGuard(IHttpContextAccessor httpContextAccessor, IOrganizationModule organization) : IScopeGuard
{
    public async Task<Result> CheckAsync(Guid unitId, CancellationToken ct = default)
    {
        var scopes = EndpointScopes.Of(httpContextAccessor.HttpContext);
        if (scopes.IsGlobal)
        {
            return Result.Success();
        }

        foreach (var scope in scopes.UnitIds)
        {
            if (await organization.IsAncestorOrSelfAsync(scope, unitId, ct).ConfigureAwait(false))
            {
                return Result.Success();
            }
        }

        return ScopeErrors.OutOfScope;
    }
}
