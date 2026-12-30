using FluentValidation;
using Pnmt.Access.Domain.Affiliations;
using Pnmt.Infrastructure.Common.Auditing;

namespace Pnmt.Access.Application.Affiliations;

[Audited("access.request-affiliation")]
public sealed record RequestAffiliationCommand(Guid InstitutionId, string Status, string? StudentNumber, string? Comment)
{
    public override string ToString() => nameof(RequestAffiliationCommand);
}
