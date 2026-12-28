using Pnmt.Infrastructure.Common.Auditing;

namespace Pnmt.Access.Application.Jobs;

/// <summary>Recopie vers le fournisseur d'identité un compte arrivé à sa date de fin, sans changer son statut.</summary>
[Audited("access.expire-account")]
public sealed record SyncExpiredAccountCommand(Guid UserId);
