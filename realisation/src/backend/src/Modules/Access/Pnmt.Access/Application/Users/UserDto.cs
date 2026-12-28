using System.Text.Json.Serialization;

namespace Pnmt.Access.Application.Users;

/// <summary><c>User</c> du contrat.</summary>
public sealed record UserDto(
    Guid Id,
    string Email,
    string DisplayName,
    string Status,
    bool StatusReservedToNational,
    string? ProviderCompany,
    DateOnly? AccountEndDate,
    DateTimeOffset? LastLoginAt,
    IReadOnlyList<RoleAssignmentDto> RoleAssignments,
    IReadOnlyList<AffiliationDto> Affiliations)
{
    /// <summary>Version de la ligne, renvoyée en ETag et non dans le corps.</summary>
    [JsonIgnore]
    public uint Version { get; init; }

    public override string ToString() => $"User {Id}";
}
