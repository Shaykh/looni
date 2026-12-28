using System.Diagnostics;

namespace Pnmt.IntegrationTests.Fixtures;

/// <summary>Horloge de test : placée à un instant choisi, elle avance ensuite au rythme réel.</summary>
public sealed class TestClock : TimeProvider
{
    private readonly Lock _sync = new();
    private DateTimeOffset _anchor = DateTimeOffset.UtcNow;
    private long _since = Stopwatch.GetTimestamp();

    /// <summary>Abrège les attentes de plus d'une minute créées pendant que ce drapeau est posé.</summary>
    public bool CompressLongDelays { get; set; }

    public DateOnly Today => DateOnly.FromDateTime(GetUtcNow().UtcDateTime);

    public override DateTimeOffset GetUtcNow()
    {
        lock (_sync)
        {
            return _anchor + Stopwatch.GetElapsedTime(_since);
        }
    }

    public void SetTo(DateOnly day, int hour, int minute = 0, int second = 0)
    {
        lock (_sync)
        {
            _anchor = new DateTimeOffset(day.ToDateTime(new TimeOnly(hour, minute, second), DateTimeKind.Utc));
            _since = Stopwatch.GetTimestamp();
        }
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
        base.CreateTimer(
            callback,
            state,
            CompressLongDelays && dueTime > TimeSpan.FromMinutes(1) ? TimeSpan.FromMilliseconds(500) : dueTime,
            period);
}
