using System.Collections.Concurrent;

namespace Pnmt.Access.Application.Identity;

/// <summary>
/// Signale dans ce processus qu'un compte a été recopié. Sert à la commande d'installation, qui s'arrête aussitôt.
/// </summary>
public sealed class IdentitySyncMonitor
{
    private readonly ConcurrentDictionary<Guid, TaskCompletionSource> _waiters = new();

    private volatile bool _tracking;

    /// <summary>Retient les recopies faites à partir de maintenant ; sans cet appel, rien n'est gardé.</summary>
    public void Track() => _tracking = true;

    public Task WaitAsync(Guid userId, TimeSpan timeout, CancellationToken ct = default) =>
        Waiter(userId).Task.WaitAsync(timeout, ct);

    public void Completed(Guid userId)
    {
        if (_tracking)
        {
            Waiter(userId).TrySetResult();
        }
    }

    private TaskCompletionSource Waiter(Guid userId) => _waiters.GetOrAdd(
        userId, _ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));
}
