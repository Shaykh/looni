using Pnmt.Infrastructure.Common.Auditing;

namespace Pnmt.Access.Application.Jobs;

/// <summary>Publie le préavis de fin d'un compte prestataire (RG-023).</summary>
[Audited("access.notify-provider-expiry")]
public sealed record NotifyProviderExpiryCommand(Guid UserId);
