using Microsoft.EntityFrameworkCore;
using Pnmt.Access.Application.Affiliations;
using Pnmt.Access.Domain.Affiliations;
using Pnmt.Access.Domain.Users;

namespace Pnmt.Access.Infrastructure;

/// <inheritdoc cref="IAffiliationStore"/>
public sealed class AffiliationStore(AccessDbContext db) : IAffiliationStore
{
    public async Task<bool> ClaimAuthenticationAsync(Guid userId, DateTimeOffset authenticatedAt, CancellationToken ct) =>
        await db.Users
            .Where(u => u.Id == userId && (u.LastLoginAt == null || u.LastLoginAt < authenticatedAt))
            .ExecuteUpdateAsync(setters => setters.SetProperty(u => u.LastLoginAt, authenticatedAt), ct)
            .ConfigureAwait(false) == 1;

    public Task<UserProfile?> FindUserAsync(Guid userId, CancellationToken ct) =>
        db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId, ct);

    public async Task<IReadOnlyList<Affiliation>> ForInstitutionAsync(
        Guid userId, Guid institutionId, CancellationToken ct) =>
        await db.Affiliations
            .Where(a => a.UserId == userId && a.InstitutionId == institutionId)
            .ToListAsync(ct)
            .ConfigureAwait(false);

    public Task<Affiliation?> FindAsync(Guid userId, Guid affiliationId, CancellationToken ct) =>
        db.Affiliations.SingleOrDefaultAsync(
            a => a.Id == affiliationId && a.UserId == userId && a.RevokedAt == null, ct);

    public Task LockRequestAsync(Guid requestId, CancellationToken ct)
    {
        var key = "access.affiliation-request:" + requestId.ToString("N");
        return db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", ct);
    }

    public Task LockAccountAffiliationsAsync(Guid userId, CancellationToken ct)
    {
        var key = "access.affiliations:" + userId.ToString("N");
        return db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", ct);
    }

    public Task<AffiliationRequest?> FindRequestAsync(Guid requestId, CancellationToken ct) =>
        db.AffiliationRequests.SingleOrDefaultAsync(r => r.Id == requestId, ct);

    public Task<bool> HasPendingRequestAsync(Guid userId, Guid institutionId, CancellationToken ct) =>
        db.AffiliationRequests.AnyAsync(
            r => r.UserId == userId && r.InstitutionId == institutionId && r.Status == AffiliationRequestStatus.Pending,
            ct);

    public void Add(Affiliation affiliation) => db.Affiliations.Add(affiliation);

    public void Add(AffiliationRequest request) => db.AffiliationRequests.Add(request);
}
