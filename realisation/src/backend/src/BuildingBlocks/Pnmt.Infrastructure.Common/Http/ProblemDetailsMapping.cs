using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Pnmt.SharedKernel;

namespace Pnmt.Infrastructure.Common.Http;

/// <summary>Traduction d'une erreur en problem+json (RFC 9457), correspondance du Guide A7.</summary>
public static class ProblemDetailsMapping
{
    private const string TypeBaseUri = "https://pnmt.ci/errors/";

    public static int ToStatusCode(ErrorCategory category) => category switch
    {
        ErrorCategory.Validation => StatusCodes.Status422UnprocessableEntity,
        ErrorCategory.NotFound => StatusCodes.Status404NotFound,
        ErrorCategory.Forbidden => StatusCodes.Status403Forbidden,
        ErrorCategory.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorCategory.Conflict => StatusCodes.Status409Conflict,
        ErrorCategory.Gone => StatusCodes.Status410Gone,
        ErrorCategory.PreconditionFailed => StatusCodes.Status412PreconditionFailed,
        ErrorCategory.PreconditionRequired => StatusCodes.Status428PreconditionRequired,
        ErrorCategory.PayloadTooLarge => StatusCodes.Status413PayloadTooLarge,
        ErrorCategory.UnsupportedMediaType => StatusCodes.Status415UnsupportedMediaType,
        ErrorCategory.Unavailable => StatusCodes.Status503ServiceUnavailable,
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, "Unknown error category."),
    };

    public static ProblemDetails ToProblemDetails(Error error, string traceIdentifier)
    {
        ArgumentNullException.ThrowIfNull(error);

        var problem = Create(error.Code, error.Message, ToStatusCode(error.Category), traceIdentifier);
        if (error is { Category: ErrorCategory.Validation, Details: not null })
        {
            problem.Extensions["errors"] = error.Details;
        }

        return problem;
    }

    /// <param name="traceIdentifier">Repli (<c>HttpContext.TraceIdentifier</c>) en l'absence d'<see cref="Activity"/>.</param>
    public static ProblemDetails Create(string code, string title, int status, string traceIdentifier)
    {
        var problem = new ProblemDetails
        {
            Type = TypeBaseUri + code,
            Title = title,
            Status = status,
        };
        problem.Extensions["code"] = code;
        problem.Extensions["traceId"] = Activity.Current?.Id ?? traceIdentifier;
        return problem;
    }
}
