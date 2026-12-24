using Microsoft.AspNetCore.Http;
using Pnmt.SharedKernel;

namespace Pnmt.Infrastructure.Common.Http;

public static class ResultHttpExtensions
{
    public static IResult ToHttpResult(this Result result, Func<IResult> onSuccess)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(onSuccess);

        return result.IsSuccess ? onSuccess() : ToProblem(result.Error);
    }

    public static IResult ToHttpResult<T>(this Result<T> result, Func<T, IResult> onSuccess)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(onSuccess);

        return result.IsSuccess ? onSuccess(result.Value) : ToProblem(result.Error);
    }

    private static DeferredProblemResult ToProblem(Error error) => new(error);

    // Le problem+json est construit à l'exécution : le repli du traceId demande le contexte HTTP.
    private sealed class DeferredProblemResult(Error error) : IResult, IStatusCodeHttpResult
    {
        public int? StatusCode { get; } = ProblemDetailsMapping.ToStatusCode(error.Category);

        public Task ExecuteAsync(HttpContext httpContext)
        {
            ArgumentNullException.ThrowIfNull(httpContext);

            var problem = ProblemDetailsMapping.ToProblemDetails(error, httpContext.TraceIdentifier);
            return TypedResults.Problem(problem).ExecuteAsync(httpContext);
        }
    }
}
