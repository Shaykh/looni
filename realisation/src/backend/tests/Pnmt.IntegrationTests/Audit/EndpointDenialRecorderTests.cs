using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Pnmt.Infrastructure.Common.Auditing;
using Shouldly;

namespace Pnmt.IntegrationTests.Audit;

/// <summary>Sans Docker : déclaration d'un endpoint audité et perte de la trace.</summary>
public sealed class EndpointDenialRecorderTests
{
    [Fact]
    public void Command_without_audited_attribute_cannot_be_declared() =>
        Should.Throw<InvalidOperationException>(() => new RouteHandlerBuilder([]).Audits<EndpointDenialRecorderTests>());

    [Fact]
    public void Resource_type_and_route_key_go_together() =>
        Should.Throw<ArgumentException>(() => new RouteHandlerBuilder([]).Audits<AuditedPing>("ledger-entry"));

    [Fact]
    public async Task Lost_trace_leaves_a_critical_log_without_personal_data()
    {
        var logs = new CapturingLoggerProvider();
        await using var services = new ServiceCollection()
            .AddLogging(logging => logging.AddProvider(logs))
            .BuildServiceProvider(); // aucun service d'audit : l'enregistrement échoue
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Method = HttpMethods.Post;
        context.Request.Headers.UserAgent = "agent-with-personal-data";
        context.SetEndpoint(new Endpoint(
            null, new EndpointMetadataCollection(new AuditedEndpointMetadata("test.action", null, null)), "test"));

        await EndpointDenialAudit.RecordAsync(context);

        var (level, message) = logs.Entries.ShouldHaveSingleItem();
        level.ShouldBe(LogLevel.Critical);
        message.ShouldBe("Audit entry lost (action test.action, outcome denied)");
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider, ILogger
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception)));

        public void Dispose()
        {
        }
    }
}
