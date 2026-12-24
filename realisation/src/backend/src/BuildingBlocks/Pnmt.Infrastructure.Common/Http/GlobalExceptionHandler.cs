using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Pnmt.SharedKernel;

namespace Pnmt.Infrastructure.Common.Http;

/// <summary>Exception non gérée : 500 problem+json sans détail technique (le détail reste dans les logs).</summary>
public sealed partial class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        var problem = exception is BadHttpRequestException badRequest
            ? ProblemDetailsMapping.Create(
                badRequest.StatusCode == StatusCodes.Status413PayloadTooLarge ? ErrorCodes.FileTooLarge : ErrorCodes.RequestInvalid,
                "Requête invalide.",
                badRequest.StatusCode,
                httpContext.TraceIdentifier)
            : ProblemDetailsMapping.Create(
                ErrorCodes.ServerError,
                "Erreur interne.",
                StatusCodes.Status500InternalServerError,
                httpContext.TraceIdentifier);

        if (problem.Status == StatusCodes.Status500InternalServerError)
        {
            LogUnhandledException(logger, exception, problem.Extensions["traceId"] as string);
        }

        httpContext.Response.StatusCode = problem.Status!.Value;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
        }).ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception (traceId {TraceId})")]
    private static partial void LogUnhandledException(ILogger logger, Exception exception, string? traceId);
}
