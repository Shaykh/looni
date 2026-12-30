using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Infrastructure.Common.Security;
using Wolverine;

namespace Pnmt.IntegrationTests.Access;

/// <summary>Publication réelle, avec une copie pour le test.</summary>
public sealed class RecordingPublisher(IMessageBus bus, ICurrentUser user, TimeProvider clock, RecordedEvents events)
    : IIntegrationEventPublisher
{
    public async Task PublishAsync<T>(T payload, Guid? scopeUnitId = null, CancellationToken ct = default)
        where T : notnull
    {
        await new WolverineIntegrationEventPublisher(bus, user, clock).PublishAsync(payload, scopeUnitId, ct);
        events.Payloads.Enqueue(payload);
    }
}
