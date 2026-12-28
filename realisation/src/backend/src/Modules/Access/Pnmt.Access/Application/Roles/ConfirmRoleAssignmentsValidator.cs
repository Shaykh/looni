using FluentValidation;
using Pnmt.Access.Application.Users;
using Pnmt.Access.Domain;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Roles;

public sealed class ConfirmRoleAssignmentsValidator : AbstractValidator<ConfirmRoleAssignmentsCommand>
{
    public const int MaxItems = 500;

    public ConfirmRoleAssignmentsValidator() => RuleFor(c => c.AssignmentIds)
        .NotEmpty()
        .Must(ids => ids is null || ids.Count <= MaxItems)
        .WithMessage($"Au plus {MaxItems} affectations.");
}
