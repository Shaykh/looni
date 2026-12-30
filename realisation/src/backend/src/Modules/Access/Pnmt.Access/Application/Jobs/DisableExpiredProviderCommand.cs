using Pnmt.Infrastructure.Common.Auditing;

namespace Pnmt.Access.Application.Jobs;

/// <summary>Désactive un compte prestataire arrivé à sa date de fin (RG-023).</summary>
[Audited("access.expire-provider-account")]
public sealed record DisableExpiredProviderCommand(Guid UserId);
