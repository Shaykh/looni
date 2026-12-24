using System.Security.Claims;
using Microsoft.AspNetCore.Http;

namespace Pnmt.Infrastructure.Common.Security;

public sealed class ClaimsCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    internal const string SubjectClaim = "sub";
    internal const string EmailClaim = "email";
    internal const string AuthenticationContextClaim = "acr";
    internal const string RoleClaim = "roles";
    private const string MfaLevel = "mfa";

    private ClaimsPrincipal? User => httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated ?? false;

    public string? Subject => Find(SubjectClaim);

    public string? Email => Find(EmailClaim);

    public IReadOnlyCollection<string> Roles =>
        IsAuthenticated ? [.. User!.FindAll(RoleClaim).Select(claim => claim.Value)] : [];

    public bool HasMfa => string.Equals(Find(AuthenticationContextClaim), MfaLevel, StringComparison.Ordinal);

    private string? Find(string claimType) => IsAuthenticated ? User!.FindFirst(claimType)?.Value : null;
}
