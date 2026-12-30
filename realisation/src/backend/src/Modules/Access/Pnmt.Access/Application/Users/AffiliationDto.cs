using System.Text.Json.Serialization;

namespace Pnmt.Access.Application.Users;

/// <summary><c>Affiliation</c> du contrat.</summary>
public sealed record AffiliationDto(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? Id,
    Guid InstitutionId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? InstitutionName,
    string Status,
    string Source,
    DateOnly? EndDate);
