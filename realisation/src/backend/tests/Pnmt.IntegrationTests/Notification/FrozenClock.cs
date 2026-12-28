namespace Pnmt.IntegrationTests.Notification;

/// <summary>Instant fixé par le test.</summary>
public sealed class FrozenClock(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}
