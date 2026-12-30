using System.Collections.Concurrent;

namespace Pnmt.IntegrationTests.Access;

/// <summary>Événements confiés à l'Outbox.</summary>
public sealed class RecordedEvents
{
    public ConcurrentQueue<object> Payloads { get; } = new();

    public IReadOnlyList<T> Of<T>() => [.. Payloads.OfType<T>()];
}
