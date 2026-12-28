using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Pnmt.Access.Application.Affiliations;
using Pnmt.Access.Domain.Affiliations;
using Pnmt.Access.Infrastructure.Configurations;
using Pnmt.Infrastructure.Common.Persistence;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.Organization.Contracts;

namespace Pnmt.Access.Infrastructure;

/// <inheritdoc cref="IAffiliationDirectory"/>
public sealed class AffiliationDirectory(
    AccessDbContext db,
    IScopeFilter scopeFilter,
    ICurrentUser currentUser,
    IHttpContextAccessor httpContext,
    IStudentNumberProtector protector,
    IOrganizationModule organization) : IAffiliationDirectory
{
    public async Task<AffiliationRequestPage> ListAsync(string status, int page, int pageSize, CancellationToken ct)
    {
        var statuses = Enum.GetValues<AffiliationRequestStatus>()
            .Where(value => string.Equals(Codes.Of(value), status, StringComparison.Ordinal))
            .ToArray();
        var query = scopeFilter.Apply(
            db.AffiliationRequests.AsNoTracking().Where(r => statuses.Contains(r.Status)),
            r => (Guid?)r.InstitutionId,
            db.Set<UnitDescendant>());

        var total = await query.CountAsync(ct).ConfigureAwait(false);
        var requests = await query
            .OrderBy(r => r.RequestedAt)
            .ThenBy(r => r.Id)
            .Skip((int)Math.Min((long)(page - 1) * pageSize, int.MaxValue))
            .Take(pageSize)
            .ToListAsync(ct)
            .ConfigureAwait(false);

        return new AffiliationRequestPage(
            page, pageSize, total, await ProjectAsync(requests, AdministeredInstitutions(), ct).ConfigureAwait(false));
    }

    public async Task<AffiliationRequestDto?> FindManagedAsync(Guid requestId, CancellationToken ct)
    {
        var requests = await db.AffiliationRequests.AsNoTracking()
            .Where(r => r.Id == requestId)
            .ToListAsync(ct)
            .ConfigureAwait(false);

        return requests.Count == 0
            ? null
            : (await ProjectAsync(requests, AdministeredInstitutions(), ct).ConfigureAwait(false))[0];
    }

    public async Task<IReadOnlyList<AffiliationRequestDto>> ForRequesterAsync(
        Guid userId, Guid? requestId, CancellationToken ct)
    {
        var requests = await db.AffiliationRequests.AsNoTracking()
            .Where(r => r.UserId == userId && (requestId == null || r.Id == requestId))
            .OrderByDescending(r => r.RequestedAt)
            .ThenByDescending(r => r.Id)
            .ToListAsync(ct)
            .ConfigureAwait(false);

        return await ProjectAsync(requests, [], ct).ConfigureAwait(false);
    }

    // Établissements dont l'acteur exerce le rôle d'administrateur ; un national-admin n'en tient rien (RG-039).
    private Guid[] AdministeredInstitutions() =>
        httpContext.HttpContext?.Features.Get<Subject>() is { } subject
            ? [.. subject.UsableAssignments(currentUser.HasMfa)
                .Where(a => string.Equals(a.Role, Role.InstitutionAdmin, StringComparison.Ordinal))
                .Select(a => a.ScopeUnitId)
                .OfType<Guid>()]
            : [];

    private async Task<IReadOnlyList<AffiliationRequestDto>> ProjectAsync(
        List<AffiliationRequest> requests, Guid[] revealedInstitutions, CancellationToken ct)
    {
        var userIds = requests.Select(r => r.UserId).Distinct().ToArray();
        var users = await db.Users.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct)
            .ConfigureAwait(false);
        var names = await organization
            .GetUnitNamesAsync([.. requests.Select(r => r.InstitutionId).Distinct()], ct)
            .ConfigureAwait(false);

        return
        [
            .. requests.Select(r => new AffiliationRequestDto(
                r.Id,
                r.UserId,
                users.GetValueOrDefault(r.UserId),
                r.InstitutionId,
                names.GetValueOrDefault(r.InstitutionId),
                Codes.Of(r.AffiliationStatus),
                r.StudentNumber is { } number && revealedInstitutions.Contains(r.InstitutionId)
                    ? protector.Unprotect(r.Id, number)
                    : null,
                r.Comment,
                Codes.Of(r.Status),
                r.RequestedAt,
                r.DecidedAt,
                r.EndDate,
                r.Reason)),
        ];
    }
}
