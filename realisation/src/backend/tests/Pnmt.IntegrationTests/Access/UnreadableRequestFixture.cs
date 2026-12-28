using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Pnmt.IntegrationTests.Fixtures;

namespace Pnmt.IntegrationTests.Access;

/// <summary>
/// API dont tous les journaux sont retenus, ceux du framework compris et à tous les niveaux, avec leurs propriétés et
/// leurs exceptions (internes comprises).
/// </summary>
public sealed class UnreadableRequestFixture(PlatformContainersFixture containers) : ApiFixture(containers)
{
    private readonly CapturingProvider _provider = new();

    public IReadOnlyCollection<string> Logs => _provider.Lines;

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        _provider.Dispose();
    }

    protected override void ConfigureServices(IServiceCollection services, string host) =>
        services.AddSingleton<ILoggerFactory>(_ => LoggerFactory.Create(logging => logging
            .SetMinimumLevel(LogLevel.Trace)
            // Ces lignes reprennent l'URL entière ; le niveau livré (Warning) les écarte.
            .AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning)
            .AddProvider(_provider)));

    private sealed class CapturingProvider : ILoggerProvider
    {
        public ConcurrentQueue<string> Lines { get; } = new();

        public ILogger CreateLogger(string categoryName) => new CapturingLogger(categoryName, Lines);

        public void Dispose()
        {
        }
    }

    private sealed class CapturingLogger(string category, ConcurrentQueue<string> lines) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            var properties = state is IEnumerable<KeyValuePair<string, object?>> pairs ? string.Join(' ', pairs) : null;
            lines.Enqueue($"{category} {formatter(state, exception)} {properties} {exception}");
        }
    }
}
