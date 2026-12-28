using System.Text.Json.Serialization;

namespace Pnmt.Access.Application.Users;

/// <summary><c>RoleAssignment</c> du contrat.</summary>
public sealed record RoleAssignmentDto(
    Guid Id,
    string Role,
    Guid? ScopeUnitId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateOnly? EndDate,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ScopeUnitName,
    DateTimeOffset GrantedAt,
    DateTimeOffset? ConfirmedAt);
