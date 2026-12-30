using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;

namespace Pnmt.Infrastructure.Common.Http;

/// <summary>
/// Ajoute le corps problem+json aux refus d'autorisation : 401 <c>auth.required</c>, 403 <c>access.denied</c> ou
/// <c>auth.mfa-required</c>. Statut et en-têtes (<c>WWW-Authenticate</c>) restent ceux du schéma d'authentification.
/// Le 403 d'un endpoint d'écriture est tracé au journal d'audit (<see cref="EndpointDenialAudit"/>).
/// </summary>
public sealed class ProblemAuthorizationResultHandler(IProblemDetailsService problemDetailsService)
    : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _default = new();

    public async Task HandleAsync(
        RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(authorizeResult);

        await _default.HandleAsync(next, context, policy, authorizeResult).ConfigureAwait(false);

        if (authorizeResult.Succeeded)
        {
            return;
        }

        if (authorizeResult.Forbidden)
        {
            await EndpointDenialAudit.RecordAsync(context).ConfigureAwait(false);
        }

        if (context.Response.HasStarted)
        {
            return;
        }

        var problem = authorizeResult.Challenged
            ? ProblemDetailsMapping.Create(
                ErrorCodes.AuthRequired,
                "Authentification requise.",
                StatusCodes.Status401Unauthorized,
                context.TraceIdentifier)
            : Forbidden(authorizeResult, context.TraceIdentifier);

        await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = problem,
        }).ConfigureAwait(false);
    }

    private static Microsoft.AspNetCore.Mvc.ProblemDetails Forbidden(PolicyAuthorizationResult result, string traceIdentifier)
    {
        var mfaRequired = result.AuthorizationFailure?.FailureReasons.OfType<MfaRequiredFailureReason>().Any() ?? false;

        return ProblemDetailsMapping.Create(
            mfaRequired ? ErrorCodes.AuthMfaRequired : ErrorCodes.AccessDenied,
            mfaRequired ? "Second facteur requis." : "Droits insuffisants.",
            StatusCodes.Status403Forbidden,
            traceIdentifier);
    }
}
