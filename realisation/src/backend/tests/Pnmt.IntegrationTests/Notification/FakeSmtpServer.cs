using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Pnmt.IntegrationTests.Notification;

/// <summary>
/// Serveur SMTP minimal qui refuse tout destinataire avec la réponse donnée, adresse comprise, comme le font de
/// nombreux serveurs : Mailpit, tel que les tests le lancent, accepte tout destinataire.
/// </summary>
public sealed class FakeSmtpServer : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stopping = new();
    private readonly Task _serving;
    private readonly string _reply;
    private readonly bool _enhancedStatusCodes;
    private int _refusals;

    /// <param name="reply">Code de la réponse, par exemple <c>550 5.1.1</c> ; l'adresse refusée est ajoutée.</param>
    /// <param name="enhancedStatusCodes">Annonce l'extension <c>ENHANCEDSTATUSCODES</c> à la réponse à EHLO.</param>
    public FakeSmtpServer(string reply, bool enhancedStatusCodes = false)
    {
        _reply = reply;
        _enhancedStatusCodes = enhancedStatusCodes;
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _serving = ServeAsync();
    }

    public int Port { get; }

    public int Refusals => Volatile.Read(ref _refusals);

    public async ValueTask DisposeAsync()
    {
        await _stopping.CancelAsync();
        _listener.Stop();
        try
        {
            await _serving;
        }
        catch (Exception exception) when (exception is OperationCanceledException or SocketException or InvalidOperationException)
        {
            // Arrêt demandé.
        }

        _stopping.Dispose();
    }

    private async Task ServeAsync()
    {
        while (!_stopping.IsCancellationRequested)
        {
            using var client = await _listener.AcceptTcpClientAsync(_stopping.Token);
            try
            {
                await TalkAsync(client);
            }
            catch (IOException)
            {
                // Le client a coupé.
            }
        }
    }

    private async Task TalkAsync(TcpClient client)
    {
        var stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.ASCII);
        await using var writer = new StreamWriter(stream, Encoding.ASCII) { AutoFlush = true, NewLine = "\r\n" };
        await writer.WriteLineAsync("220 fake ready");
        while (await reader.ReadLineAsync(_stopping.Token) is { } line)
        {
            if (line.StartsWith("RCPT TO:", StringComparison.OrdinalIgnoreCase))
            {
                Interlocked.Increment(ref _refusals);
                await writer.WriteLineAsync($"{_reply} {line["RCPT TO:".Length..]} refused");
            }
            else if (_enhancedStatusCodes && line.StartsWith("EHLO", StringComparison.OrdinalIgnoreCase))
            {
                await writer.WriteLineAsync("250-fake");
                await writer.WriteLineAsync("250 ENHANCEDSTATUSCODES");
            }
            else if (line.StartsWith("QUIT", StringComparison.OrdinalIgnoreCase))
            {
                await writer.WriteLineAsync("221 bye");
                return;
            }
            else
            {
                await writer.WriteLineAsync("250 ok");
            }
        }
    }
}
