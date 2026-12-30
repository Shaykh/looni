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

public sealed class CreateUserValidator : AbstractValidator<CreateUserCommand>
{
    public const int EmailMaxLength = 254;

    public CreateUserValidator()
    {
        RuleFor(c => c.Email).NotEmpty().EmailAddress().MaximumLength(EmailMaxLength);
        RuleFor(c => c.DisplayName).NotEmpty().MaximumLength(UserProfile.DisplayNameMaxLength);
        RuleFor(c => c.ProviderCompany).MaximumLength(UserProfile.ProviderCompanyMaxLength);
        RuleFor(c => c.RoleAssignments).NotEmpty();
        RuleForEach(c => c.RoleAssignments).NotNull().SetValidator(new RoleInputValidator());

        // RG-023.
        When(IsProvider, () =>
        {
            RuleFor(c => c.ProviderCompany).NotEmpty();
            RuleFor(c => c.AccountEndDate).NotNull();
        });
    }

    private static bool IsProvider(CreateUserCommand command) => command.RoleAssignments?.Any(
        input => string.Equals(input?.Role, Role.DigitizationProvider, StringComparison.Ordinal)) == true;
}
