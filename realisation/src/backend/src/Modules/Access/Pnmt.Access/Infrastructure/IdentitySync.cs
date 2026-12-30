using Pnmt.Access.Application.Identity;
using Wolverine;

namespace Pnmt.Access.Infrastructure;

/// <summary>Dans un handler, le bus est celui de la commande : le message part avec sa transaction (Outbox).</summary>
public sealed class IdentitySync(IMessageBus bus) : IIdentitySync
{
    public Task RequestAsync(Guid userId) => bus.PublishAsync(new SyncIdentityAccount(userId)).AsTask();
}
