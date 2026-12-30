using Microsoft.EntityFrameworkCore;
using Pnmt.Access.Application.Users;
using Pnmt.Access.Domain.Roles;
using Pnmt.Access.Domain.Users;
using Pnmt.Infrastructure.Common.Security;

namespace Pnmt.Access.Infrastructure;

/// <inheritdoc cref="IUserAccounts"/>
public sealed class UserAccounts(AccessDbContext db) : IUserAccounts
{
    private const string NationalAdminsLock = "access.national-admins";

    public Task LockNationalAdminsAsync(CancellationToken ct) => db.Database.ExecuteSqlAsync(
        $"SELECT pg_advisory_xact_lock(hashtextextended({NationalAdminsLock}, 0))", ct);

    public Task<UserProfile?> FindAsync(Guid userId, CancellationToken ct) =>
        db.Users.SingleOrDefaultAsync(u => u.Id == userId, ct);

    public Task<UserProfile?> FindByEmailAsync(string email, CancellationToken ct) =>
        db.Users.SingleOrDefaultAsync(u => u.Email == email, ct);

    public Task<bool> EmailExistsAsync(string email, CancellationToken ct) =>
        db.Users.AnyAsync(u => u.Email == email, ct);

    public async Task<IReadOnlyList<RoleAssignment>> ActiveAssignmentsAsync(
        Guid userId, DateOnly today, CancellationToken ct) =>
        await db.RoleAssignments
            .Where(a => a.UserId == userId && a.RevokedAt == null && (a.EndDate == null || a.EndDate >= today))
            .ToListAsync(ct)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<RoleAssignment>> ActiveAssignmentsByIdAsync(
        IReadOnlyCollection<Guid> assignmentIds, DateOnly today, CancellationToken ct) =>
        await db.RoleAssignments
            .Where(a => assignmentIds.Contains(a.Id) && a.RevokedAt == null && (a.EndDate == null || a.EndDate >= today))
            .ToListAsync(ct)
            .ConfigureAwait(false);

    public Task<bool> IsAssignedAsync(Guid userId, string role, Guid? scopeUnitId, CancellationToken ct) =>
        db.RoleAssignments.AnyAsync(
            a => a.UserId == userId && a.Role == role && a.ScopeUnitId == scopeUnitId && a.RevokedAt == null, ct);

    public Task<bool> IsProviderAsync(Guid userId, CancellationToken ct) =>
        db.RoleAssignments.MakingProvider(db.Users).AnyAsync(a => a.UserId == userId, ct);

    public Task<int> CountPermanentNationalAdminsAsync(Guid exceptUserId, CancellationToken ct) =>
        db.Users
            .Where(u => u.Id != exceptUserId && u.Status == UserStatus.Active && u.AccountEndDate == null
                && u.MfaLoginAt != null
                && db.RoleAssignments.Any(a => a.UserId == u.Id && a.Role == Role.NationalAdmin
                    && a.RevokedAt == null && a.EndDate == null))
            .CountAsync(ct);

    public Task<bool> AnyNationalAdminAsync(CancellationToken ct) =>
        db.RoleAssignments.AnyAsync(a => a.Role == Role.NationalAdmin && a.RevokedAt == null, ct);

    public void Add(UserProfile user) => db.Users.Add(user);

    public void Add(RoleAssignment assignment) => db.RoleAssignments.Add(assignment);

    public void RequireActivation(Guid userId) => db.PendingActivations.Add(new PendingActivation(userId));
}
