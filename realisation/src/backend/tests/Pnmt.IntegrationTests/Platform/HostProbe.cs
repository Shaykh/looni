namespace Pnmt.IntegrationTests.Platform;

/// <summary>Singleton propre à chaque hôte : dit lequel a exécuté un handler.</summary>
public sealed class HostProbe(string host, DeliveryLog log)
{
    public void Record(Guid id, string transport) => log.Add(new Delivery(host, id, transport));
}
