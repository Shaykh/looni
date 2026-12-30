using Npgsql;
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

    /// <summary>
    /// Base PostgreSQL et virtual host RabbitMQ neufs dans les conteneurs : isole une classe de test d'une autre.
    /// </summary>
    public async Task<IReadOnlyDictionary<string, string?>> CreateIsolatedSettingsAsync()
    {
        var name = "t" + Guid.NewGuid().ToString("N")[..12];

        await using (var connection = new NpgsqlConnection(PostgresConnectionString))
        {
            await connection.OpenAsync();
            // Nom généré ci-dessus : un identifiant ne peut pas être paramétré.
            await using var command = new NpgsqlCommand($"CREATE DATABASE {name}", connection);
            await command.ExecuteNonQueryAsync();
        }

        var settings = new Dictionary<string, string?>(GetSettings(), StringComparer.Ordinal)
        {
            ["ConnectionStrings:Pnmt"] =
                new NpgsqlConnectionStringBuilder(PostgresConnectionString) { Database = name }.ConnectionString,
            ["Pnmt:Messaging:VirtualHost"] = name,
        };
        await RabbitMqCtlAsync("add_vhost", name);
        await RabbitMqCtlAsync("set_permissions", "-p", name, settings["Pnmt:Messaging:UserName"]!, ".*", ".*", ".*");

        return settings;
    }

    /// <summary>Commande d'administration du broker ; renvoie sa sortie standard.</summary>
    public async Task<string> RabbitMqCtlAsync(params string[] arguments)
    {
        var result = await RabbitMq.ExecAsync(["rabbitmqctl", "--quiet", .. arguments]);
        return result.ExitCode == 0
            ? result.Stdout
            : throw new InvalidOperationException($"rabbitmqctl {arguments[0]} failed: {result.Stderr}");
    }

    public virtual async ValueTask InitializeAsync()
    {
        _postgres = new PostgreSqlBuilder("postgres:17.12")
            .WithDatabase("pnmt")
            // Un serveur pour toutes les classes : chaque hôte de test garde ses propres connexions.
            .WithCommand("-c", "max_connections=300")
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
