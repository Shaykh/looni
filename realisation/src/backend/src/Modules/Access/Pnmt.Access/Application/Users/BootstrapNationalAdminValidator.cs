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

public sealed class BootstrapNationalAdminValidator : AbstractValidator<BootstrapNationalAdminCommand>
{
    public BootstrapNationalAdminValidator() =>
        RuleFor(c => c.Email).NotEmpty().EmailAddress().MaximumLength(CreateUserValidator.EmailMaxLength);
}
