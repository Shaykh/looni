using System.Net;

namespace Pnmt.Audit.Domain;

/// <summary>Ligne du journal d'audit (Sécurité §10). Écrite une fois, jamais modifiée.</summary>
public sealed class AuditEntry
{
    public required Guid Id { get; init; }

    public required DateTimeOffset OccurredAt { get; init; }

    public Guid? ActorUserId { get; init; }

    public required IReadOnlyList<string> ActorRoles { get; init; }

    public required string Action { get; init; }

    public string? ResourceType { get; init; }

    public Guid? ResourceId { get; init; }

    public Guid? ScopeUnitId { get; init; }

    public IPAddress? Ip { get; init; }

    public string? UserAgent { get; init; }

    public required string CorrelationId { get; init; }

    public string? Before { get; init; }

    public string? After { get; init; }

    public required string Outcome { get; init; }
}
