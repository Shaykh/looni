using FluentValidation;
using Pnmt.Access.Application.Identity;
using Pnmt.Access.Application.Roles;
using Pnmt.Access.Contracts.IntegrationEvents;
using Pnmt.Access.Domain;
using Pnmt.Access.Domain.Roles;
using Pnmt.Access.Domain.Users;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Identity;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.Organization.Contracts;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Users;

[Audited("access.create-user")]
public sealed record CreateUserCommand(
    string Email,
    string DisplayName,
    string? ProviderCompany,
    DateOnly? AccountEndDate,
    IReadOnlyList<RoleInput> RoleAssignments) : IProvisioningCommand
{
    public IdentityProvisioning Provisioning { get; } = new();

    public override string ToString() => nameof(CreateUserCommand);
}
