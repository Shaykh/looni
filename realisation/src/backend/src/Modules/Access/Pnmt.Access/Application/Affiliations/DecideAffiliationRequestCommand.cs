using FluentValidation;
using Pnmt.Access.Domain.Affiliations;
using Pnmt.Infrastructure.Common.Auditing;

namespace Pnmt.Access.Application.Affiliations;

[Audited("access.decide-affiliation-request")]
public sealed record DecideAffiliationRequestCommand(Guid RequestId, string Decision, DateOnly? EndDate, string? Reason)
{
    public override string ToString() => $"{nameof(DecideAffiliationRequestCommand)} {RequestId}";
}
