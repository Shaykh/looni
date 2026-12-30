using FluentValidation;
using Pnmt.Access.Application.Identity;
using Pnmt.Access.Application.Roles;
using Pnmt.Access.Domain;
using Pnmt.Access.Domain.Users;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Users;

[Audited("access.update-user")]
public sealed record UpdateUserCommand(
    Guid UserId,
    uint ExpectedVersion,
    string? DisplayName,
    string? Status,
    string? ProviderCompany,
    DateOnly? AccountEndDate,
    bool RemovesAccountEndDate = false)
{
    public override string ToString() => $"{nameof(UpdateUserCommand)} {UserId}";
}
