using FluentValidation;
using Pnmt.Access.Domain.Affiliations;
using Pnmt.Infrastructure.Common.Auditing;

namespace Pnmt.Access.Application.Affiliations;

public sealed class RequestAffiliationValidator : AbstractValidator<RequestAffiliationCommand>
{
    public const int StudentNumberMaxLength = 50;

    public RequestAffiliationValidator()
    {
        RuleFor(c => c.InstitutionId).NotEmpty();
        RuleFor(c => c.Status).Must(status => AffiliationCodes.Statuses.Contains(status, StringComparer.Ordinal))
            .WithMessage("Statut inconnu.");
        RuleFor(c => c.StudentNumber).MaximumLength(StudentNumberMaxLength);
        RuleFor(c => c.Comment).MaximumLength(AffiliationRequest.CommentMaxLength);
    }
}
