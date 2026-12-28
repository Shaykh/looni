using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pnmt.SharedKernel;

namespace Pnmt.Infrastructure.Common.Http;

/// <summary>
/// Validation en échec : 422 <c>validation.failed</c> avec <c>errors</c> par champ. Conflit de version à
/// l'enregistrement : 412 <c>concurrency.stale</c>. Autre exception non gérée : 500
/// problem+json sans détail technique (le détail reste dans les logs).
/// </summary>
public sealed partial class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        var problem = exception switch
        {
            BadHttpRequestException badRequest => ProblemDetailsMapping.Create(
                badRequest.StatusCode == StatusCodes.Status413PayloadTooLarge ? ErrorCodes.FileTooLarge : ErrorCodes.RequestInvalid,
                "Requête invalide.",
                badRequest.StatusCode,
                httpContext.TraceIdentifier),
            ValidationException validation => ProblemDetailsMapping.ToProblemDetails(ToError(validation), httpContext.TraceIdentifier),
            // Deux écritures ont passé le contrôle d'ETag sur la même version : la seconde échoue à l'enregistrement.
            DbUpdateConcurrencyException => ProblemDetailsMapping.ToProblemDetails(Stale, httpContext.TraceIdentifier),
            _ => ProblemDetailsMapping.Create(
                ErrorCodes.ServerError,
                "Erreur interne.",
                StatusCodes.Status500InternalServerError,
                httpContext.TraceIdentifier),
        };

        if (problem.Status == StatusCodes.Status500InternalServerError)
        {
            LogUnhandledException(logger, exception, problem.Extensions["traceId"] as string);
        }

        httpContext.Response.StatusCode = problem.Status!.Value;
        var written = await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
        }).ConfigureAwait(false);
        if (!written)
        {
            // En-tête Accept sans JSON : l'exception ne doit pas repartir, son message reprend la valeur reçue.
            await TypedResults.Problem(problem).ExecuteAsync(httpContext).ConfigureAwait(false);
        }

        return true;
    }

    private static readonly Error Stale = new(
        ErrorCodes.ConcurrencyStale, "La ressource a été modifiée entre-temps.", ErrorCategory.PreconditionFailed);

    private static Error ToError(ValidationException exception) => new(
        ErrorCodes.ValidationFailed,
        "Données invalides.",
        ErrorCategory.Validation,
        exception.Errors
            .GroupBy(failure => ToCamelCasePath(failure.PropertyName), StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => group.Select(failure => failure.ErrorMessage).ToArray(),
                StringComparer.Ordinal));

    // "Items[0].FirstName" -> "items[0].firstName" (noms du contrat).
    private static string ToCamelCasePath(string propertyName) =>
        string.Join('.', propertyName.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception (traceId {TraceId})")]
    private static partial void LogUnhandledException(ILogger logger, Exception exception, string? traceId);
}
