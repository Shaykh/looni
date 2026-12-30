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

    // Posé par le middleware de résolution (AuthorizationSetup.UsePnmtSubject).
    private Security.Subject? Resolved => httpContextAccessor.HttpContext?.Features.Get<Security.Subject>();

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated ?? false;

    public string? Subject => Find(SubjectClaim);

    public string? Email => Find(EmailClaim);

    public IReadOnlyCollection<string> Roles =>
        IsAuthenticated ? [.. User!.FindAll(RoleClaim).Select(claim => claim.Value)] : [];

    public bool HasMfa => User is { } user && HasSecondFactor(user);

    public Guid? UserId => Resolved?.UserId;

    public IReadOnlyCollection<string> UsableRoles => Resolved is { } subject
        ? [.. subject.UsableAssignments(HasMfa).Select(assignment => assignment.Role).Distinct(StringComparer.Ordinal)]
        : [];

    public IReadOnlyCollection<SubjectAffiliation> Affiliations => Resolved?.Affiliations ?? [];

    /// <summary>Vrai si le jeton vient d'une authentification avec second facteur.</summary>
    public static bool HasSecondFactor(ClaimsPrincipal user) =>
        user?.Identity?.IsAuthenticated == true
        && string.Equals(user.FindFirst(AuthenticationContextClaim)?.Value, MfaLevel, StringComparison.Ordinal);

    private string? Find(string claimType) => IsAuthenticated ? User!.FindFirst(claimType)?.Value : null;
}
