using Microsoft.AspNetCore.Authorization;

namespace Pnmt.Infrastructure.Common.Security;

/// <summary>
/// Unique exigence d'une politique de rôle (Guide A8) : au moins un rôle utilisable parmi ceux admis.
/// </summary>
public sealed class RolePolicyRequirement(IReadOnlyList<string> roles) : IAuthorizationRequirement
{
    public IReadOnlyList<string> Roles { get; } = roles;
}
