using System.Reflection;
using System.Text.Json.Serialization;
using Pnmt.SharedKernel.Messaging;

namespace Pnmt.Infrastructure.Common.Messaging;

/// <summary>Enveloppe commune (catalogue des événements §3) d'une commande de traitement.</summary>
public sealed record IntegrationCommandEnvelope<T> : IIntegrationCommandEnvelope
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

    [JsonIgnore]
    public string Queue => typeof(T).GetCustomAttribute<IntegrationCommandAttribute>()?.Queue
        ?? throw new InvalidOperationException($"Type '{typeof(T).FullName}' is not marked with [IntegrationCommand].");
}
