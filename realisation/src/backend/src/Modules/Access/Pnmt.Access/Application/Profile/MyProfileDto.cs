using Pnmt.Access.Application.Affiliations;
using Pnmt.Access.Application.Users;

namespace Pnmt.Access.Application.Profile;

/// <summary><c>MyProfile</c> du contrat.</summary>
public sealed record MyProfileDto(
    Guid Id,
    string Email,
    string DisplayName,
    IReadOnlyList<RoleAssignmentDto> Roles,
    IReadOnlyList<AffiliationDto> Affiliations,
    IReadOnlyList<AffiliationRequestDto> AffiliationRequests,
    IReadOnlyList<GuestGrantDto> GuestGrants,
    NotificationPreferences NotificationPreferences)
{
    public override string ToString() => $"MyProfile {Id}";
}
