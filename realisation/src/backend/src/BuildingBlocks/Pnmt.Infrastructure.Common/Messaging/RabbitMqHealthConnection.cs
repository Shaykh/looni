using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace Pnmt.Infrastructure.Common.Messaging;

/// <summary>Connexion RabbitMQ dédiée à la sonde de disponibilité, réutilisée entre deux sondes.</summary>
public sealed class RabbitMqHealthConnection(IOptions<MessagingOptions> options) : IAsyncDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IConnection? _connection;

    public async Task<IConnection> GetAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_connection is null)
            {
                var factory = new ConnectionFactory
                {
                    HostName = options.Value.Host,
                    Port = options.Value.Port,
                    VirtualHost = options.Value.VirtualHost,
                    UserName = options.Value.UserName,
                    Password = options.Value.Password,
                };
                _connection = await factory.CreateConnectionAsync().ConfigureAwait(false);
            }

            return _connection;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync().ConfigureAwait(false);
        }

        _gate.Dispose();
    }
}
