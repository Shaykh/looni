using Microsoft.Extensions.Internal;

namespace Pnmt.IntegrationTests.Security;

/// <summary>
/// Horloge avançable : l'heure réelle plus un décalage. Elle commande à la fois l'expiration en mémoire et
/// l'échéance que HybridCache vérifie sur les valeurs relues de Valkey.
/// </summary>
public sealed class TestClock : TimeProvider, ISystemClock
{
    private long _offsetTicks;

    public DateTimeOffset UtcNow => GetUtcNow();

    public override DateTimeOffset GetUtcNow() =>
        System.GetUtcNow() + TimeSpan.FromTicks(Interlocked.Read(ref _offsetTicks));

    public void Advance(TimeSpan duration) => Interlocked.Add(ref _offsetTicks, duration.Ticks);
}
