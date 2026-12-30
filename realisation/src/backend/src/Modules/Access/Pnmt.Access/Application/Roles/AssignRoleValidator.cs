using FluentValidation;
using Pnmt.Access.Application.Identity;
using Pnmt.Access.Application.Users;
using Pnmt.Access.Contracts.IntegrationEvents;
using Pnmt.Access.Domain;
using Pnmt.Access.Domain.Roles;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.Organization.Contracts;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Roles;

public sealed class AssignRoleValidator : AbstractValidator<AssignRoleCommand>
{
    public AssignRoleValidator() => RuleFor(c => c.Role)
        .Must(role => RoleRules.All.Contains(role, StringComparer.Ordinal))
        .WithMessage("Rôle inconnu.");
}
