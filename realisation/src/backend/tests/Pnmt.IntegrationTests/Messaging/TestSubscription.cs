using System.Diagnostics;
using System.Text.Json;
using RabbitMQ.Client;

namespace Pnmt.IntegrationTests.Messaging;

/// <summary>Lecture brute des messages : le corps reçu est exactement le JSON du catalogue.</summary>
public sealed class TestSubscription(IConnection connection, IChannel channel, string queueName) : IAsyncDisposable
{
    public async Task<JsonElement?> ReceiveAsync(TimeSpan timeout, CancellationToken ct)
    {
        var elapsed = Stopwatch.StartNew();
        do
        {
            var delivery = await channel.BasicGetAsync(queueName, autoAck: true, ct);
            if (delivery is not null)
            {
                using var document = JsonDocument.Parse(delivery.Body);
                return document.RootElement.Clone();
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100), ct);
        }
        while (elapsed.Elapsed < timeout);

        return null;
    }

    public async ValueTask DisposeAsync()
    {
        await channel.DisposeAsync();
        await connection.DisposeAsync();
    }
}
