using System.Text.Json.Serialization;

namespace Pnmt.Organization.Application.Units;

/// <summary>Schéma <c>HistoryEntry</c> du contrat.</summary>
public sealed record HistoryEntryDto(
    DateTimeOffset OccurredAt,
    string Action,
    string ActorDisplayName,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Comment,
    IReadOnlyList<HistoryChangeDto> Changes);
