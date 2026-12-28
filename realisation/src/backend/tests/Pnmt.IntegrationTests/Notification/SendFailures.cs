using System.Collections.Concurrent;

namespace Pnmt.IntegrationTests.Notification;

/// <summary>Adresses dont le prochain envoi échoue une fois.</summary>
public sealed class SendFailures
{
    private readonly ConcurrentDictionary<string, bool> _once = new(StringComparer.OrdinalIgnoreCase);

    public void FailOnce(string address) => _once[address] = true;

    public bool Take(string address) => _once.TryRemove(address, out _);
}
