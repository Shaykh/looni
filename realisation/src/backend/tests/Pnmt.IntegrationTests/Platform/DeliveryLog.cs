using System.Collections.Concurrent;

namespace Pnmt.IntegrationTests.Platform;

/// <summary>Traitements observés, tous hôtes confondus.</summary>
public sealed class DeliveryLog
{
    private readonly ConcurrentQueue<Delivery> _deliveries = new();

    public void Add(Delivery delivery) => _deliveries.Enqueue(delivery);

    public IReadOnlyList<Delivery> Of(Guid id) => [.. _deliveries.Where(delivery => delivery.Id == id)];
}
