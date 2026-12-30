namespace Pnmt.IntegrationTests.Security;

/// <summary>Retient deux participants jusqu'à l'arrivée du second.</summary>
public sealed class WriteGate
{
    private readonly TaskCompletionSource _open = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _arrived;

    public Task ArriveAsync(CancellationToken ct)
    {
        if (Interlocked.Increment(ref _arrived) >= 2)
        {
            _open.TrySetResult();
        }

        return _open.Task.WaitAsync(TimeSpan.FromSeconds(30), ct);
    }
}
