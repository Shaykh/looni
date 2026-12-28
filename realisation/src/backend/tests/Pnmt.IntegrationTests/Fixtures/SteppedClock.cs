using System.Threading.Channels;

namespace Pnmt.IntegrationTests.Fixtures;

/// <summary>
/// Horloge factice immobile : chaque attente demandée est remise au test, qui la fait écouler quand il veut.
/// </summary>
public sealed class SteppedClock(DateTimeOffset start) : TimeProvider
{
    private readonly Channel<Wait> _waits = Channel.CreateUnbounded<Wait>();
    private DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow() => _now;

    /// <summary>Prochaine attente demandée.</summary>
    public async Task<TimeSpan> NextDelayAsync(CancellationToken ct)
    {
        _current = await _waits.Reader.ReadAsync(ct).AsTask().WaitAsync(TimeSpan.FromSeconds(30), ct);
        return _current.Delay;
    }

    /// <summary>Avance du délai demandé et réveille celui qui attend.</summary>
    public void Elapse()
    {
        var wait = _current ?? throw new InvalidOperationException("No delay has been requested.");
        _current = null;
        _now += wait.Delay;
        wait.Fire();
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        _waits.Writer.TryWrite(new Wait(dueTime, () => callback(state)));
        return new StoppedTimer();
    }

    private Wait? _current;

    private sealed record Wait(TimeSpan Delay, Action Fire);

    private sealed class StoppedTimer : ITimer
    {
        public bool Change(TimeSpan dueTime, TimeSpan period) => true;

        public void Dispose()
        {
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
