using FluentValidation;
using Pnmt.Access.Application.Identity;
using Pnmt.Access.Application.Roles;
using Pnmt.Access.Domain;
using Pnmt.Access.Domain.Users;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Users;

public sealed class UpdateUserValidator : AbstractValidator<UpdateUserCommand>
{
    private static readonly string[] Statuses = ["active", "suspended", "disabled"];

    public UpdateUserValidator()
    {
        RuleFor(c => c.DisplayName).NotEmpty().MaximumLength(UserProfile.DisplayNameMaxLength)
            .When(c => c.DisplayName is not null);
        RuleFor(c => c.Status).Must(status => Statuses.Contains(status, StringComparer.Ordinal))
            .WithMessage("Statut inconnu.").When(c => c.Status is not null);
        RuleFor(c => c.ProviderCompany).MaximumLength(UserProfile.ProviderCompanyMaxLength);
    }
}
