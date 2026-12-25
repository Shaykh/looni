namespace Pnmt.Infrastructure.Common.Auditing;

/// <summary>
/// Message local durable vers le module Audit (D5). Il porte des données personnelles : il reste dans PostgreSQL
/// et ne transite jamais par RabbitMQ.
/// </summary>
public sealed record RecordAuditEntry
{
    public Guid Id { get; init; }

    public DateTimeOffset OccurredAt { get; init; }

    public Guid? ActorUserId { get; init; }

    public IReadOnlyList<string> ActorRoles { get; init; } = [];

    public required string Action { get; init; }

    public string? ResourceType { get; init; }

    public Guid? ResourceId { get; init; }

    public Guid? ScopeUnitId { get; init; }

    public string? Ip { get; init; }

    public string? UserAgent { get; init; }

    public required string CorrelationId { get; init; }

    /// <summary>Document JSON, secrets masqués.</summary>
    public string? Before { get; init; }

    /// <inheritdoc cref="Before"/>
    public string? After { get; init; }

    /// <summary>Une valeur de <see cref="AuditOutcome"/>.</summary>
    public string Outcome { get; init; } = AuditOutcome.Success;

    // Un message journalisé par mégarde ne doit révéler aucune donnée personnelle.
    public override string ToString() => $"{nameof(RecordAuditEntry)} {Id} {Action} {Outcome}";
}
