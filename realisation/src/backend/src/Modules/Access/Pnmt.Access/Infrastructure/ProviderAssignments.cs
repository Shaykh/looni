using Pnmt.Access.Domain.Roles;
using Pnmt.Access.Domain.Users;
using Pnmt.Infrastructure.Common.Security;

namespace Pnmt.Access.Infrastructure;

/// <summary>
/// Affectations qui font d'un compte un prestataire (RG-023) : non révoquées, échues comprises, et celles que le
/// traitement quotidien a révoquées à leur échéance. Une révocation manuelle porte toujours sur une affectation non
/// échue : la date de fin antérieure au jour de la révocation désigne donc une révocation pour échéance. Celles qui
/// sont terminées avant le retrait de la date de fin du compte (<see cref="UserProfile.ProviderEndedOn"/>) ne
/// comptent plus.
/// </summary>
internal static class ProviderAssignments
{
    public static IQueryable<RoleAssignment> MakingProvider(
        this IQueryable<RoleAssignment> assignments, IQueryable<UserProfile> users) =>
        assignments.Where(a => a.Role == Role.DigitizationProvider
            && (a.RevokedAt == null
                || (a.EndDate != null && a.EndDate < DateOnly.FromDateTime(a.RevokedAt.Value.UtcDateTime)))
            && !users.Any(u => u.Id == a.UserId && u.ProviderEndedOn != null && a.EndDate < u.ProviderEndedOn));
}
