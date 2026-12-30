using FluentValidation;

namespace Pnmt.Access.Application.Roles;

public sealed class RoleInputValidator : AbstractValidator<RoleInput>
{
    public RoleInputValidator() => RuleFor(input => input.Role)
        .Must(role => RoleRules.All.Contains(role, StringComparer.Ordinal))
        .WithMessage("Rôle inconnu.");
}
