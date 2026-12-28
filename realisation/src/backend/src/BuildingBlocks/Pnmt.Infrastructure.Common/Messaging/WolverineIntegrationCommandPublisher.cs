using System.Reflection;
using Pnmt.SharedKernel.Messaging;
using Wolverine;

namespace Pnmt.Infrastructure.Common.Messaging;

/// <summary>Construit l'enveloppe d'une commande et la confie au bus Wolverine courant.</summary>
public sealed class WolverineIntegrationCommandPublisher(IMessageBus bus, TimeProvider clock) : IIntegrationCommandPublisher
{
    private const string CommandType = "command";

    public async Task PublishAsync<T>(T payload, IIntegrationEventEnvelope cause, CancellationToken ct = default)
        where T : notnull
    {
        ArgumentNullException.ThrowIfNull(payload);
        ArgumentNullException.ThrowIfNull(cause);
        ct.ThrowIfCancellationRequested();

        var payloadType = typeof(T);
        var attribute = payloadType.GetCustomAttribute<IntegrationCommandAttribute>()
            ?? throw new InvalidOperationException(
                $"Type '{payloadType.FullName}' is not marked with [IntegrationCommand] and cannot be published.");

        await bus.PublishAsync(new IntegrationCommandEnvelope<T>
        {
            EventId = Guid.CreateVersion7(),
            EventType = CommandType,
            EventName = attribute.Name,
            EventVersion = EnvelopeMetadata.ParseVersion(attribute.Name),
            Topic = MessagingSetup.CommandsExchange,
            Producer = EnvelopeMetadata.GetProducer(payloadType.Assembly),
            OccurredAt = clock.GetUtcNow(),
            CorrelationId = cause.CorrelationId,
            CausationId = cause.EventId,
            ActorUserId = cause.ActorUserId,
            ScopeUnitId = cause.ScopeUnitId,
            DataClassification = attribute.Classification,
            Payload = payload,
        }).ConfigureAwait(false);
    }
}
