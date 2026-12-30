using System.Text.Json;
using FluentValidation;
using Pnmt.Access.Application.Users;
using Pnmt.Access.Domain;
using Pnmt.Access.Domain.Users;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Profile;

public sealed class UpdateMyProfileValidator : AbstractValidator<UpdateMyProfileCommand>
{
    public UpdateMyProfileValidator() =>
        RuleFor(c => c.DisplayName).NotEmpty().MaximumLength(UserProfile.DisplayNameMaxLength)
            .When(c => c.DisplayName is not null);
}
