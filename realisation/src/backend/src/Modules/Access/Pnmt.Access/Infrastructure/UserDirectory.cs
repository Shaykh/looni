using Microsoft.EntityFrameworkCore;
using Pnmt.Access.Application.Users;
using Pnmt.Access.Domain.Affiliations;
using Pnmt.Access.Domain.Roles;
using Pnmt.Access.Domain.Users;
using Pnmt.Access.Infrastructure.Configurations;
using Pnmt.Infrastructure.Common.Persistence;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.Organization.Contracts;

namespace Pnmt.Access.Infrastructure;

/// <inheritdoc cref="IUserDirectory"/>
public sealed class UserDirectory(
    AccessDbContext db,
    IScopeFilter scopeFilter,
    ICurrentUser currentUser,
    IOrganizationModule organization,
    TimeProvider clock) : IUserDirectory
{
    private const string Escape = "\\";

    private bool IsNational => currentUser.UsableRoles.Contains(Role.NationalAdmin, StringComparer.Ordinal);

    private DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    public Task<bool> IsVisibleAsync(Guid userId, CancellationToken ct) =>
        VisibleUsers(VisibleAssignments(), VisibleAffiliations()).AnyAsync(u => u.Id == userId, ct);

    public async Task<UserDto?> FindAsync(Guid userId, CancellationToken ct)
    {
        var assignments = VisibleAssignments();
        var affiliations = VisibleAffiliations();
        var users = await VisibleUsers(assignments, affiliations)
            .Where(u => u.Id == userId)
            .ToListAsync(ct)
            .ConfigureAwait(false);

        return users.Count == 0
            ? null
            : (await ProjectAsync(users, assignments, affiliations, ct).ConfigureAwait(false))[0];
    }

    public async Task<UserPage> ListAsync(UserFilter filter, int page, int pageSize, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var assignments = VisibleAssignments();
        var affiliations = VisibleAffiliations();
        var query = VisibleUsers(assignments, affiliations);

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var pattern = "%" + filter.Search.Trim()
                .Replace(Escape, Escape + Escape, StringComparison.Ordinal)
                .Replace("%", Escape + "%", StringComparison.Ordinal)
                .Replace("_", Escape + "_", StringComparison.Ordinal) + "%";
            query = query.Where(u => EF.Functions.ILike(u.DisplayName, pattern, Escape)
                || EF.Functions.ILike(u.Email, pattern, Escape));
        }

        if (!string.IsNullOrEmpty(filter.Status))
        {
            var statuses = Enum.GetValues<UserStatus>()
                .Where(status => string.Equals(Codes.Of(status), filter.Status, StringComparison.Ordinal))
                .ToArray();
            query = query.Where(u => statuses.Contains(u.Status));
        }

        if (!string.IsNullOrEmpty(filter.Role))
        {
            var role = filter.Role;
            query = query.Where(u => assignments.Any(a => a.UserId == u.Id && a.Role == role));
        }

        if (filter.UnitId is { } unitId)
        {
            var descendants = db.Set<UnitDescendant>();
            query = query.Where(u =>
                assignments.Any(a => a.UserId == u.Id
                    && descendants.Any(d => d.AncestorId == unitId && (Guid?)d.DescendantId == a.ScopeUnitId))
                || affiliations.Any(a => a.UserId == u.Id
                    && descendants.Any(d => d.AncestorId == unitId && d.DescendantId == a.InstitutionId)));
        }

        var total = await query.CountAsync(ct).ConfigureAwait(false);
        var users = await query
            .OrderBy(u => u.DisplayName)
            .ThenBy(u => u.Id)
            .Skip((int)Math.Min((long)(page - 1) * pageSize, int.MaxValue))
            .Take(pageSize)
            .ToListAsync(ct)
            .ConfigureAwait(false);

        return new UserPage(
            page, pageSize, total, await ProjectAsync(users, assignments, affiliations, ct).ConfigureAwait(false));
    }

    // RG-018, RG-023 : rôles qui réservent au national-admin la levée d'un arrêt, hors portée de l'acteur comprise.
    // Une requête pour toute la page.
    private async Task<HashSet<Guid>> ReservedRoleHoldersAsync(Guid[] ids, CancellationToken ct)
    {
        var today = Today;
        var holders = await db.RoleAssignments.AsNoTracking()
            .MakingProvider(db.Users)
            .Where(a => ids.Contains(a.UserId))
            .Select(a => a.UserId)
            .Union(db.RoleAssignments
                .Where(a => ids.Contains(a.UserId) && a.RevokedAt == null
                    && (a.Role == Role.InstitutionAdmin || a.Role == Role.NationalAdmin)
                    && (a.EndDate == null || a.EndDate >= today))
                .Select(a => a.UserId))
            .ToListAsync(ct)
            .ConfigureAwait(false);
        return [.. holders];
    }

    private IQueryable<RoleAssignment> VisibleAssignments()
    {
        var today = Today;
        var active = db.RoleAssignments.AsNoTracking()
            .Where(a => a.RevokedAt == null && (a.EndDate == null || a.EndDate >= today));
        return IsNational
            ? active
            : scopeFilter.Apply(active, a => a.ScopeUnitId, db.Set<UnitDescendant>());
    }

    private IQueryable<Affiliation> VisibleAffiliations()
    {
        var today = Today;
        var active = db.Affiliations.AsNoTracking()
            .Where(a => a.RevokedAt == null && (a.EndDate == null || a.EndDate >= today));
        return IsNational
            ? active
            : scopeFilter.Apply(active, a => (Guid?)a.InstitutionId, db.Set<UnitDescendant>());
    }

    // H6 : sans affectation ni affiliation dans sa portée, un compte est invisible d'un institution-admin.
    private IQueryable<UserProfile> VisibleUsers(
        IQueryable<RoleAssignment> assignments, IQueryable<Affiliation> affiliations)
    {
        var users = db.Users.AsNoTracking();
        return IsNational
            ? users
            : users.Where(u => assignments.Any(a => a.UserId == u.Id) || affiliations.Any(a => a.UserId == u.Id));
    }

    private async Task<IReadOnlyList<UserDto>> ProjectAsync(
        List<UserProfile> users,
        IQueryable<RoleAssignment> assignments,
        IQueryable<Affiliation> affiliations,
        CancellationToken ct)
    {
        var ids = users.Select(u => u.Id).ToArray();
        var roles = await assignments.Where(a => ids.Contains(a.UserId))
            .OrderBy(a => a.Id).ToListAsync(ct).ConfigureAwait(false);
        var links = await affiliations.Where(a => ids.Contains(a.UserId))
            .OrderBy(a => a.Id).ToListAsync(ct).ConfigureAwait(false);
        // RG-037, à partir des seules affectations visibles de l'acteur (H2).
        var institutions = await RoleAffiliations.InstitutionsAsync(organization, roles, ct).ConfigureAwait(false);
        var unitIds = roles.Select(a => a.ScopeUnitId).OfType<Guid>()
            .Concat(links.Select(a => a.InstitutionId))
            .Concat(institutions.Values)
            .Distinct()
            .ToArray();
        var names = await organization.GetUnitNamesAsync(unitIds, ct).ConfigureAwait(false);
        var reserved = await ReservedRoleHoldersAsync(ids, ct).ConfigureAwait(false);

        return
        [
            .. users.Select(u => new UserDto(
                u.Id,
                u.Email,
                u.DisplayName,
                Codes.Of(u.Status),
                u.Status != UserStatus.Active && (!u.StatusLiftableByInstitution || reserved.Contains(u.Id)),
                u.ProviderCompany,
                u.AccountEndDate,
                u.LastLoginAt,
                [.. roles.Where(a => a.UserId == u.Id).Select(a => new RoleAssignmentDto(
                    a.Id,
                    a.Role,
                    a.ScopeUnitId,
                    a.EndDate,
                    a.ScopeUnitId is { } unit ? names.GetValueOrDefault(unit) : null,
                    a.GrantedAt,
                    a.ConfirmedAt))],
                [
                    .. links.Where(a => a.UserId == u.Id).Select(a => new AffiliationDto(
                        a.Id,
                        a.InstitutionId,
                        names.GetValueOrDefault(a.InstitutionId),
                        Codes.Of(a.Status),
                        Codes.Of(a.Source),
                        a.EndDate)),
                    .. RoleAffiliations.Of(roles.Where(a => a.UserId == u.Id), institutions)
                        .Select(link => RoleAffiliations.ToDto(link, names)),
                ])
            {
                Version = u.Version,
            }),
        ];
    }
}
