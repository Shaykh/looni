using FluentValidation;
using Pnmt.Access.Domain.Affiliations;
using Pnmt.Infrastructure.Common.Auditing;

namespace Pnmt.Access.Application.Affiliations;

public sealed class DecideAffiliationRequestValidator : AbstractValidator<DecideAffiliationRequestCommand>
{
    public DecideAffiliationRequestValidator(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);

        RuleFor(c => c.Decision)
            .Must(decision => decision is AffiliationCodes.Approve or AffiliationCodes.Reject)
            .WithMessage("Décision inconnue.");
        RuleFor(c => c.Reason).MaximumLength(AffiliationRequest.ReasonMaxLength);
        When(c => string.Equals(c.Decision, AffiliationCodes.Reject, StringComparison.Ordinal), () => RuleFor(c => c.Reason).NotEmpty());

        // RG-036 : date de fin future, à 5 ans au plus.
        When(c => string.Equals(c.Decision, AffiliationCodes.Approve, StringComparison.Ordinal), () => RuleFor(c => c.EndDate)
            .NotNull()
            .Must(end => end is null || (end > Today(clock) && end <= AffiliationLimits.LatestEndDate(Today(clock))))
            .WithMessage("La date de fin doit être future et à 5 ans au plus."));
    }

    private static DateOnly Today(TimeProvider clock) => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
}
