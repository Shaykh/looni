using System.Text.Json.Serialization;

namespace Pnmt.Access.Application.Affiliations;

/// <summary><c>AffiliationRequest</c> du contrat.</summary>
public sealed record AffiliationRequestDto(
    Guid Id,
    Guid UserId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? UserDisplayName,
    Guid InstitutionId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? InstitutionName,
    string AffiliationStatus,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? StudentNumber,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Comment,
    string Status,
    DateTimeOffset RequestedAt,
    DateTimeOffset? DecidedAt,
    DateOnly? EndDate,
    string? Reason)
{
    public override string ToString() => $"AffiliationRequest {Id}";
}
