using FluentValidation;
using Pnmt.Access.Application.Users;
using Pnmt.Infrastructure.Common.Auditing;

namespace Pnmt.Access.Application.Affiliations;

public sealed class UpdateAffiliationValidator : AbstractValidator<UpdateAffiliationCommand>
{
    public const int ReasonMaxLength = 1000;

    public UpdateAffiliationValidator(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);

        RuleFor(c => c.Reason).NotEmpty().MaximumLength(ReasonMaxLength);
        RuleFor(c => c.Status).Must(status => AffiliationCodes.Statuses.Contains(status, StringComparer.Ordinal))
            .WithMessage("Statut inconnu.").When(c => c.Status is not null);
        RuleFor(c => c.EndDate)
            .Must(end =>
            {
                var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
                return end >= today && end <= AffiliationLimits.LatestEndDate(today);
            })
            .WithMessage("La date de fin ne peut être ni passée ni à plus de 5 ans.")
            .When(c => c.EndDate is not null);
    }
}
