using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Pnmt.Infrastructure.Common.Security;

namespace Pnmt.Access.UnitTests;

/// <summary>Requête HTTP telle que la voient l'autorisation et la portée : jeton, sujet résolu, endpoint.</summary>
internal static class Requests
{
    public static DefaultHttpContext Of(
        Subject? subject, bool mfa = true, string[]? tokenRoles = null, params object[] endpointMetadata)
    {
        Claim[] claims =
        [
            new("sub", "keycloak-sub"),
            new("acr", mfa ? "mfa" : "pwd"),
            .. (tokenRoles ?? []).Select(role => new Claim("roles", role)),
        ];
        var context = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test")) };
        if (subject is not null)
        {
            context.Features.Set(subject);
        }

        context.SetEndpoint(new Endpoint(requestDelegate: null, new EndpointMetadataCollection(endpointMetadata), "test"));
        return context;
    }

    public static DefaultHttpContext For(string policy, Subject? subject, bool mfa = true) =>
        Of(subject, mfa, tokenRoles: null, new AuthorizeAttribute(policy));

    public static Subject With(params SubjectAssignment[] assignments) => new(Guid.CreateVersion7(), assignments, []);

    public static IHttpContextAccessor Accessor(HttpContext? context) => new HttpContextAccessor { HttpContext = context };
}
