using Microsoft.EntityFrameworkCore;
using Pnmt.Access.Application.Affiliations;
using Pnmt.Access.Application.Profile;
using Pnmt.Access.Application.Users;
using Pnmt.Access.Infrastructure.Configurations;
using Pnmt.Organization.Contracts;

namespace Pnmt.Access.Infrastructure;

/// <inheritdoc cref="IMyProfileReader"/>
public sealed class MyProfileReader(
    AccessDbContext db,
    IAffiliationDirectory requests,
    IOrganizationModule organization,
    TimeProvider clock) : IMyProfileReader
{
    public async Task<MyProfileDto?> FindAsync(Guid userId, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId, ct).ConfigureAwait(false);
        if (user is null)
        {
            return null;
        }

        // Toutes les affectations actives, rôles sensibles compris : le front en déduit l'élévation (D1).
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var roles = await db.RoleAssignments.AsNoTracking()
            .Where(a => a.UserId == userId && a.RevokedAt == null && (a.EndDate == null || a.EndDate >= today))
            .OrderBy(a => a.Id)
            .ToListAsync(ct)
            .ConfigureAwait(false);
        var recorded = await db.Affiliations.AsNoTracking()
            .Where(a => a.UserId == userId && a.RevokedAt == null && a.StartDate <= today
                && (a.EndDate == null || a.EndDate >= today))
            .OrderBy(a => a.Id)
            .ToListAsync(ct)
            .ConfigureAwait(false);

        var implicitLinks = await RoleAffiliations.OfAsync(organization, roles, ct).ConfigureAwait(false);
        var names = await organization.GetUnitNamesAsync(
            [.. roles.Select(a => a.ScopeUnitId).OfType<Guid>()
                .Concat(recorded.Select(a => a.InstitutionId))
                .Concat(implicitLinks.Select(a => a.InstitutionId))
                .Distinct()],
            ct).ConfigureAwait(false);

        return new MyProfileDto(
            user.Id,
            user.Email,
            user.DisplayName,
            [.. roles.Select(a => new RoleAssignmentDto(
                a.Id,
                a.Role,
                a.ScopeUnitId,
                a.EndDate,
                a.ScopeUnitId is { } unit ? names.GetValueOrDefault(unit) : null,
                a.GrantedAt,
                a.ConfirmedAt))],
            [
                .. recorded.Select(a => new AffiliationDto(
                    a.Id,
                    a.InstitutionId,
                    names.GetValueOrDefault(a.InstitutionId),
                    Codes.Of(a.Status),
                    Codes.Of(a.Source),
                    a.EndDate)),
                .. implicitLinks.Select(a => RoleAffiliations.ToDto(a, names)),
            ],
            await requests.ForRequesterAsync(userId, requestId: null, ct).ConfigureAwait(false),
            [],
            NotificationPreferencesJson.Read(user.NotificationPrefs));
    }
}
