using FluentValidation;
using Pnmt.Access.Application.Identity;
using Pnmt.Access.Contracts.IntegrationEvents;
using Pnmt.Access.Domain;
using Pnmt.Access.Domain.Roles;
using Pnmt.Access.Domain.Users;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Identity;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Users;

/// <summary>Premier administrateur national, créé à l'installation (RG-027).</summary>
[Audited("access.bootstrap-admin")]
public sealed record BootstrapNationalAdminCommand(string Email) : IProvisioningCommand
{
    public IdentityProvisioning Provisioning { get; } = new();

    public override string ToString() => nameof(BootstrapNationalAdminCommand);
}
