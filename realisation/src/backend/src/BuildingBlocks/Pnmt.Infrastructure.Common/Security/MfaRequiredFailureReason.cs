using Microsoft.AspNetCore.Authorization;

namespace Pnmt.Infrastructure.Common.Security;

/// <summary>
/// Raison d'échec d'une politique dont le second facteur est le seul obstacle : la réponse porte alors
/// <c>auth.mfa-required</c> au lieu d'<c>access.denied</c>. Un gestionnaire d'exigence la produit par
/// <c>context.Fail(new MfaRequiredFailureReason(this))</c>.
/// </summary>
public sealed class MfaRequiredFailureReason(IAuthorizationHandler handler)
    : AuthorizationFailureReason(handler, "A second authentication factor is required.");
