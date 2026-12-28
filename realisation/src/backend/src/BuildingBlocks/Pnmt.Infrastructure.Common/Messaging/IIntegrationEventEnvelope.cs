namespace Pnmt.Infrastructure.Common.Messaging;

/// <summary>Vue non générique de l'enveloppe, utilisée pour le routage.</summary>
public interface IIntegrationEventEnvelope
{
    Guid EventId { get; }

    string EventName { get; }

    string CorrelationId { get; }

    Guid? ActorUserId { get; }

    Guid? ScopeUnitId { get; }
}
