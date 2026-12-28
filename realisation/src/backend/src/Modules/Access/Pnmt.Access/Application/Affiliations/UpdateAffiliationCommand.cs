using FluentValidation;
using Pnmt.Access.Application.Users;
using Pnmt.Infrastructure.Common.Auditing;

namespace Pnmt.Access.Application.Affiliations;

[Audited("access.update-affiliation")]
public sealed record UpdateAffiliationCommand(
    Guid UserId, Guid AffiliationId, string? Status, DateOnly? EndDate, bool? Revoked, string Reason)
{
    public override string ToString() => $"{nameof(UpdateAffiliationCommand)} {AffiliationId}";
}
