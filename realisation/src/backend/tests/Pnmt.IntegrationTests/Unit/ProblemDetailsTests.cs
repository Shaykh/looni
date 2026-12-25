using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Pnmt.Infrastructure.Common.Http;
using Pnmt.SharedKernel;
using Shouldly;

namespace Pnmt.IntegrationTests.Unit;

/// <summary>Tests sans Docker : correspondance du Guide A7 et corps problem+json.</summary>
public sealed class ProblemDetailsTests
{
    private const string TraceIdentifier = "trace-identifier-1";

    [Theory]
    [InlineData(ErrorCategory.Validation, 422)]
    [InlineData(ErrorCategory.NotFound, 404)]
    [InlineData(ErrorCategory.Forbidden, 403)]
    [InlineData(ErrorCategory.Unauthorized, 401)]
    [InlineData(ErrorCategory.Conflict, 409)]
    [InlineData(ErrorCategory.Gone, 410)]
    [InlineData(ErrorCategory.PreconditionFailed, 412)]
    [InlineData(ErrorCategory.PreconditionRequired, 428)]
    [InlineData(ErrorCategory.PayloadTooLarge, 413)]
    [InlineData(ErrorCategory.UnsupportedMediaType, 415)]
    [InlineData(ErrorCategory.Unavailable, 503)]
    public void Category_maps_to_status(ErrorCategory category, int status) =>
        ProblemDetailsMapping.ToStatusCode(category).ShouldBe(status);

    [Fact]
    public async Task Validation_failure_is_written_as_problem_json_with_errors()
    {
        Activity.Current = null;
        var details = new Dictionary<string, string[]>(StringComparer.Ordinal) { ["title"] = ["required"] };
        Result result = new Error(ErrorCodes.ValidationFailed, "Données invalides.", ErrorCategory.Validation, details);

        var (context, body) = await ExecuteAsync(result.ToHttpResult(() => Results.Ok()));

        context.Response.StatusCode.ShouldBe(422);
        context.Response.ContentType.ShouldStartWith("application/problem+json");
        body.GetProperty("type").GetString().ShouldBe("https://pnmt.ci/errors/validation.failed");
        body.GetProperty("code").GetString().ShouldBe("validation.failed");
        body.GetProperty("errors").GetProperty("title")[0].GetString().ShouldBe("required");
        body.GetProperty("traceId").GetString().ShouldBe(TraceIdentifier);
    }

    [Fact]
    public async Task Errors_are_omitted_outside_validation()
    {
        Result<int> result = new Error(ErrorCodes.DocumentNotFound, "Introuvable.", ErrorCategory.NotFound);

        var (context, body) = await ExecuteAsync(result.ToHttpResult(_ => Results.Ok()));

        context.Response.StatusCode.ShouldBe(404);
        body.GetProperty("code").GetString().ShouldBe("document.not-found");
        body.TryGetProperty("errors", out _).ShouldBeFalse();
    }

    [Fact]
    public void TraceId_is_the_current_activity_when_there_is_one()
    {
        using var activity = new Activity("test").Start();

        var problem = ProblemDetailsMapping.Create(ErrorCodes.ServerError, "Erreur.", 500, TraceIdentifier);

        problem.Extensions["traceId"].ShouldBe(activity.Id);
    }

    [Fact]
    public async Task Exception_handler_falls_back_to_the_trace_identifier()
    {
        Activity.Current = null;
        await using var services = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        var handler = new GlobalExceptionHandler(
            services.GetRequiredService<IProblemDetailsService>(),
            NullLogger<GlobalExceptionHandler>.Instance);
        using var stream = new MemoryStream();
        var context = new DefaultHttpContext { RequestServices = services, TraceIdentifier = TraceIdentifier };
        context.Response.Body = stream;

        var handled = await handler.TryHandleAsync(context, new InvalidOperationException("secret"), TestContext.Current.CancellationToken);

        handled.ShouldBeTrue();
        context.Response.StatusCode.ShouldBe(500);
        using var document = JsonDocument.Parse(stream.ToArray());
        document.RootElement.GetProperty("code").GetString().ShouldBe("server.error");
        document.RootElement.GetProperty("traceId").GetString().ShouldBe(TraceIdentifier);
    }

    private static async Task<(HttpContext Context, JsonElement Body)> ExecuteAsync(IResult result)
    {
        await using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        using var stream = new MemoryStream();
        var context = new DefaultHttpContext { RequestServices = services, TraceIdentifier = TraceIdentifier };
        context.Response.Body = stream;

        await result.ExecuteAsync(context);

        using var document = JsonDocument.Parse(stream.ToArray());
        return (context, document.RootElement.Clone());
    }
}
