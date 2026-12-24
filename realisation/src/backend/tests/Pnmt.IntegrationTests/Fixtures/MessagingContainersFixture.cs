using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace Pnmt.IntegrationTests.Fixtures;

/// <summary>PostgreSQL et RabbitMQ jetables (mêmes versions que l'infrastructure locale). Demande Docker.</summary>
public class MessagingContainersFixture : IAsyncLifetime
{
    private const string VirtualHost = "pnmt";

    // Construits à l'initialisation : une fixture dérivée peut échouer avant tout accès à Docker.
    private PostgreSqlContainer? _postgres;
    private RabbitMqContainer? _rabbitMq;

    private PostgreSqlContainer Postgres => _postgres ?? throw new InvalidOperationException("PostgreSQL is not started.");

    private RabbitMqContainer RabbitMq => _rabbitMq ?? throw new InvalidOperationException("RabbitMQ is not started.");

    public string PostgresConnectionString => Postgres.GetConnectionString();

    public Uri RabbitMqUri => new(RabbitMq.GetConnectionString().TrimEnd('/') + "/" + VirtualHost);

    /// <summary>Configuration applicative pointant sur les conteneurs.</summary>
    public virtual IReadOnlyDictionary<string, string?> GetSettings()
    {
        var uri = new Uri(RabbitMq.GetConnectionString());
        var credentials = uri.UserInfo.Split(':', 2);

        return new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["ConnectionStrings:Pnmt"] = PostgresConnectionString,
            ["Pnmt:Messaging:Host"] = uri.Host,
            ["Pnmt:Messaging:Port"] = uri.Port.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["Pnmt:Messaging:VirtualHost"] = VirtualHost,
            ["Pnmt:Messaging:UserName"] = Uri.UnescapeDataString(credentials[0]),
            ["Pnmt:Messaging:Password"] = Uri.UnescapeDataString(credentials[1]),
        };
    }

    public virtual async ValueTask InitializeAsync()
    {
        _postgres = new PostgreSqlBuilder("postgres:17.12")
            .WithDatabase("pnmt")
            .Build();
        _rabbitMq = new RabbitMqBuilder("rabbitmq:4.4.2-management")
            .WithEnvironment("RABBITMQ_DEFAULT_VHOST", VirtualHost)
            .WithUsername("pnmt")
            .WithPassword(Guid.NewGuid().ToString("N"))
            .Build();

        await _postgres.StartAsync();
        await _rabbitMq.StartAsync();
    }

    public virtual async ValueTask DisposeAsync()
    {
        if (_rabbitMq is not null)
        {
            await _rabbitMq.DisposeAsync();
        }

        if (_postgres is not null)
        {
            await _postgres.DisposeAsync();
        }

        GC.SuppressFinalize(this);
    }
}
