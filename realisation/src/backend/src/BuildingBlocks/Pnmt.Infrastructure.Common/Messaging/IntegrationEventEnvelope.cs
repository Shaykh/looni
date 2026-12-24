using System.Text.Json.Serialization;
using Pnmt.SharedKernel.Messaging;

namespace Pnmt.Infrastructure.Common.Messaging;

/// <summary>Enveloppe commune des messages (catalogue des événements §3).</summary>
public sealed record IntegrationEventEnvelope<T> : IIntegrationEventEnvelope
{
    public required Guid EventId { get; init; }

    public required string EventType { get; init; }

    public required string EventName { get; init; }

    public required int EventVersion { get; init; }

    public required string Topic { get; init; }

    public required string Producer { get; init; }

    public required DateTimeOffset OccurredAt { get; init; }

    public required string CorrelationId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? CausationId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? ActorUserId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? ScopeUnitId { get; init; }

    public required DataClassification DataClassification { get; init; }

    public required T Payload { get; init; }
}
