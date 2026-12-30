using System.Globalization;
using System.Text;
using Pnmt.IntegrationTests.Fixtures;
using RabbitMQ.Client;

namespace Pnmt.IntegrationTests.Notification;

/// <summary>Lecture brute d'une file du virtual host de la classe, en-têtes compris.</summary>
public sealed class BrokerTap(IConnection connection, IChannel channel, string queue) : IAsyncDisposable
{
    /// <summary>File temporaire liée à un exchange : elle reçoit une copie de ce qui y passe ensuite.</summary>
    public static async Task<BrokerTap> OpenAsync(ApiFixture api, string exchange, string routingKey)
    {
        var (connection, channel) = await ConnectAsync(api);
        var queue = await channel.QueueDeclareAsync(cancellationToken: TestContext.Current.CancellationToken);
        await channel.QueueBindAsync(
            queue.QueueName, exchange, routingKey, cancellationToken: TestContext.Current.CancellationToken);
        return new BrokerTap(connection, channel, queue.QueueName);
    }

    /// <summary>Lecture d'une file existante, qui consomme ses messages.</summary>
    public static async Task<BrokerTap> ReadAsync(ApiFixture api, string queue)
    {
        var (connection, channel) = await ConnectAsync(api);
        return new BrokerTap(connection, channel, queue);
    }

    /// <summary>Corps des messages présents ; leurs en-têtes vont dans <paramref name="headers"/>.</summary>
    public async Task<IReadOnlyList<string>> DrainAsync(ICollection<string>? headers = null)
    {
        var bodies = new List<string>();
        while (await channel.BasicGetAsync(queue, autoAck: true, TestContext.Current.CancellationToken) is { } message)
        {
            bodies.Add(Encoding.UTF8.GetString(message.Body.Span));
            foreach (var (key, value) in message.BasicProperties.Headers ?? new Dictionary<string, object?>(StringComparer.Ordinal))
            {
                headers?.Add($"{key}={(value is byte[] bytes ? Encoding.UTF8.GetString(bytes) : value)}");
            }
        }

        return bodies;
    }

    public async ValueTask DisposeAsync()
    {
        await channel.DisposeAsync();
        await connection.DisposeAsync();
    }

    private static async Task<(IConnection Connection, IChannel Channel)> ConnectAsync(ApiFixture api)
    {
        var settings = api.Settings;
        var factory = new ConnectionFactory
        {
            HostName = settings["Pnmt:Messaging:Host"]!,
            Port = int.Parse(settings["Pnmt:Messaging:Port"]!, CultureInfo.InvariantCulture),
            UserName = settings["Pnmt:Messaging:UserName"]!,
            Password = settings["Pnmt:Messaging:Password"]!,
            VirtualHost = api.VirtualHost,
        };
        var connection = await factory.CreateConnectionAsync(TestContext.Current.CancellationToken);
        return (connection, await connection.CreateChannelAsync(cancellationToken: TestContext.Current.CancellationToken));
    }
}
