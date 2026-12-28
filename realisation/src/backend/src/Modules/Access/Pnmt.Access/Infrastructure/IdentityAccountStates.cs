using Microsoft.EntityFrameworkCore;
using Pnmt.Access.Application.Identity;

namespace Pnmt.Access.Infrastructure;

/// <inheritdoc cref="IIdentityAccountStates"/>
public sealed class IdentityAccountStates(AccessDbContext db, TimeProvider clock) : IIdentityAccountStates
{
    public Task LockAsync(Guid userId, CancellationToken ct)
    {
        var key = "access.identity-sync:" + userId.ToString("N");
        return db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", ct);
    }

    public async Task<IdentityAccountState?> FindAsync(Guid userId, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId, ct).ConfigureAwait(false);
        if (user is null)
        {
            return null;
        }

        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var roles = await db.RoleAssignments.AsNoTracking()
            .Where(a => a.UserId == userId && a.RevokedAt == null && (a.EndDate == null || a.EndDate >= today))
            .Select(a => a.Role)
            .Distinct()
            .ToArrayAsync(ct)
            .ConfigureAwait(false);

        var pending = await db.PendingActivations.AnyAsync(p => p.UserId == userId, ct).ConfigureAwait(false);
        return new IdentityAccountState(user.ExternalId, user.IsUsableOn(today), roles, pending);
    }

    public Task ActivationSentAsync(Guid userId, CancellationToken ct) =>
        db.PendingActivations.Where(p => p.UserId == userId).ExecuteDeleteAsync(ct);
}
