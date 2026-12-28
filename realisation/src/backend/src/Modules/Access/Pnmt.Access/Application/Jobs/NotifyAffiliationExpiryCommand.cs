using Pnmt.Infrastructure.Common.Auditing;

namespace Pnmt.Access.Application.Jobs;

/// <summary>Publie le préavis d'échéance d'une affiliation (RG-038).</summary>
[Audited("access.notify-affiliation-expiry")]
public sealed record NotifyAffiliationExpiryCommand(Guid AffiliationId, Guid UserId);
