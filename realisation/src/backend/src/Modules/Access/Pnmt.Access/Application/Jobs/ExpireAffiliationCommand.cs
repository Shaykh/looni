using Pnmt.Infrastructure.Common.Auditing;

namespace Pnmt.Access.Application.Jobs;

/// <summary>Publie l'échéance d'une affiliation, une seule fois.</summary>
[Audited("access.expire-affiliation")]
public sealed record ExpireAffiliationCommand(Guid AffiliationId, Guid UserId);
