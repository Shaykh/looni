using System.Diagnostics;
using System.Reflection;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel.Messaging;
using Wolverine;

namespace Pnmt.Infrastructure.Common.Messaging;

/// <summary>
/// Construit l'enveloppe et la confie au bus Wolverine courant : dans un handler transactionnel,
/// le message est enregistré dans l'Outbox avec la transaction EF Core.
/// </summary>
public sealed class WolverineIntegrationEventPublisher(IMessageBus bus, ICurrentUser currentUser, TimeProvider clock)
    : IIntegrationEventPublisher
{
    private const string EventType = "event";

    public async Task PublishAsync<T>(T payload, Guid? scopeUnitId = null, CancellationToken ct = default)
        where T : notnull
    {
        ArgumentNullException.ThrowIfNull(payload);
        ct.ThrowIfCancellationRequested();

        var payloadType = typeof(T);
        var attribute = payloadType.GetCustomAttribute<IntegrationEventAttribute>()
            ?? throw new InvalidOperationException(
                $"Type '{payloadType.FullName}' is not marked with [IntegrationEvent] and cannot be published.");

        var envelope = new IntegrationEventEnvelope<T>
        {
            EventId = Guid.CreateVersion7(),
            EventType = EventType,
            EventName = attribute.Name,
            EventVersion = EnvelopeMetadata.ParseVersion(attribute.Name),
            Topic = MessagingSetup.EventsExchange,
            Producer = EnvelopeMetadata.GetProducer(payloadType.Assembly),
            OccurredAt = clock.GetUtcNow(),
            CorrelationId = Activity.Current?.Id ?? Guid.CreateVersion7().ToString(),
            CausationId = (bus as IMessageContext)?.Envelope?.Message is IIntegrationEventEnvelope cause ? cause.EventId : null,
            ActorUserId = currentUser.UserId,
            ScopeUnitId = scopeUnitId,
            DataClassification = attribute.Classification,
            Payload = payload,
        };

        await bus.PublishAsync(envelope).ConfigureAwait(false);
    }
}
