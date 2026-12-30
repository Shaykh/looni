using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.IntegrationTests.Fixtures;
using RabbitMQ.Client;
using Wolverine;
using Wolverine.EntityFrameworkCore;

namespace Pnmt.IntegrationTests.Messaging;

/// <summary>Hôte configuré par <c>UsePnmtMessaging</c>, avec le module de test.</summary>
public sealed class MessagingHostFixture : IAsyncLifetime
{
    private const string RoutingKey = "test.sample-created.v1";

    private readonly MessagingContainersFixture _containers = new();
    private IHost? _host;

    private IHost Host => _host ?? throw new InvalidOperationException("The host is not started.");

    public async ValueTask InitializeAsync()
    {
        await _containers.InitializeAsync();

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(_containers.GetSettings()).Build();
        var applicationName = typeof(MessagingHostFixture).Assembly.GetName().Name!;

        var builder = new HostBuilder()
            .ConfigureHostConfiguration(config => config.AddInMemoryCollection(
                new Dictionary<string, string?>(StringComparer.Ordinal) { [HostDefaults.ApplicationKey] = applicationName }))
            .ConfigureServices(services =>
            {
                services.AddLogging();
                services.AddPnmtCurrentUser();
                services.AddDbContextWithWolverineIntegration<TestDbContext>(
                    options => options.UseNpgsql(_containers.PostgresConnectionString),
                    MessagingSetup.StorageSchema);
            });
        builder.UsePnmtMessaging(configuration, []);
        _host = builder.Build();

        await using (var scope = _host.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<TestDbContext>().Database.ExecuteSqlRawAsync(
                """
                CREATE SCHEMA IF NOT EXISTS testmodule;
                CREATE TABLE IF NOT EXISTS testmodule.sample (id uuid PRIMARY KEY, label text NOT NULL);
                """);
        }

        await _host.StartAsync();
    }

    public async Task InvokeAsync(object command, CancellationToken ct)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync(command, ct);
    }

    public async Task<bool> SampleExistsAsync(Guid id, CancellationToken ct)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<TestDbContext>().Samples.AnyAsync(s => s.Id == id, ct);
    }

    /// <summary>File temporaire liée à l'exchange d'événements, à créer avant de publier.</summary>
    public async Task<TestSubscription> SubscribeAsync(CancellationToken ct)
    {
        var factory = new ConnectionFactory { Uri = _containers.RabbitMqUri };
        var connection = await factory.CreateConnectionAsync(ct);
        var channel = await connection.CreateChannelAsync(cancellationToken: ct);
        var queue = await channel.QueueDeclareAsync(cancellationToken: ct);
        await channel.QueueBindAsync(queue.QueueName, MessagingSetup.EventsExchange, RoutingKey, cancellationToken: ct);
        return new TestSubscription(connection, channel, queue.QueueName);
    }

    public async ValueTask DisposeAsync()
    {
        if (_host is not null)
        {
            await _host.StopAsync();
            _host.Dispose();
        }

        await _containers.DisposeAsync();
    }
}
