using Microsoft.EntityFrameworkCore;
using Pnmt.Access.Application.Jobs;
using Pnmt.Access.Domain.Roles;
using Pnmt.Access.Domain.Users;
using Pnmt.Infrastructure.Common.Scheduling;
using Pnmt.Infrastructure.Common.Security;

namespace Pnmt.Access.Infrastructure;

/// <inheritdoc cref="IExpiryStore"/>
public sealed class ExpiryStore(AccessDbContext db) : IExpiryStore
{
    public Task<IReadOnlyList<DailyJobItem>> ProvidersToDisableAsync(DateOnly today, Guid after, CancellationToken ct)
    {
        var providers = db.RoleAssignments.MakingProvider(db.Users);
        return BatchAsync(
            db.Users
                .Where(u => u.Id > after && u.Status != UserStatus.Disabled && u.AccountEndDate <= today
                    && providers.Any(a => a.UserId == u.Id))
                .OrderBy(u => u.Id)
                .Select(u => new DailyJobItem(u.Id, u.Id)),
            ct);
    }

    public Task<IReadOnlyList<DailyJobItem>> AccountsToSyncAsync(DateOnly today, Guid after, CancellationToken ct)
    {
        var providers = db.RoleAssignments.MakingProvider(db.Users);
        return BatchAsync(
            db.Users
                .Where(u => u.Id > after && u.Status != UserStatus.Disabled && u.AccountEndDate <= today
                    && !db.AccountExpiryMarks.Any(m => m.UserId == u.Id
                        && m.Kind == AccountExpiryMark.IdentitySynced && m.EndDate == u.AccountEndDate)
                    && !providers.Any(a => a.UserId == u.Id))
                .OrderBy(u => u.Id)
                .Select(u => new DailyJobItem(u.Id, u.Id)),
            ct);
    }

    public Task<IReadOnlyList<DailyJobItem>> AssignmentsToRevokeAsync(DateOnly today, Guid after, CancellationToken ct) =>
        BatchAsync(
            db.RoleAssignments
                .Where(a => a.Id > after && a.RevokedAt == null && a.EndDate < today)
                .OrderBy(a => a.Id)
                .Select(a => new DailyJobItem(a.Id, a.UserId)),
            ct);

    public Task<IReadOnlyList<DailyJobItem>> AffiliationsToExpireAsync(
        DateOnly today, Guid after, CancellationToken ct) =>
        BatchAsync(
            db.Affiliations
                .Where(a => a.Id > after && a.RevokedAt == null && a.EndDate < today
                    && (a.ExpiryPublishedFor == null || a.ExpiryPublishedFor != a.EndDate))
                .OrderBy(a => a.Id)
                .Select(a => new DailyJobItem(a.Id, a.UserId)),
            ct);

    public Task<IReadOnlyList<DailyJobItem>> AffiliationsToNotifyAsync(
        DateOnly today, Guid after, CancellationToken ct)
    {
        var horizon = today.AddDays(ExpiryRules.NoticeDays);
        return BatchAsync(
            db.Affiliations
                .Where(a => a.Id > after && a.RevokedAt == null && a.EndDate >= today && a.EndDate <= horizon
                    && !a.ExpiryNoticeEndDates.Contains(a.EndDate!.Value))
                .OrderBy(a => a.Id)
                .Select(a => new DailyJobItem(a.Id, a.UserId)),
            ct);
    }

    public Task<IReadOnlyList<DailyJobItem>> StudentNumbersToEraseAsync(
        DateOnly today, Guid after, CancellationToken ct)
    {
        var threshold = ExpiryRules.ErasureThreshold(today);
        return BatchAsync(
            db.AffiliationRequests
                .Where(r => r.Id > after && r.StudentNumber != null && r.DecidedAt < threshold)
                .OrderBy(r => r.Id)
                .Select(r => new DailyJobItem(r.Id, r.UserId)),
            ct);
    }

    public Task<IReadOnlyList<DailyJobItem>> ProvidersToNotifyAsync(DateOnly today, Guid after, CancellationToken ct)
    {
        var horizon = today.AddDays(ExpiryRules.NoticeDays);
        // Le critère de la désactivation : qui va être désactivé est prévenu (RG-023).
        var providers = db.RoleAssignments.MakingProvider(db.Users);
        return BatchAsync(
            db.Users
                .Where(u => u.Id > after && u.Status != UserStatus.Disabled && u.AccountEndDate > today
                    && u.AccountEndDate <= horizon
                    && providers.Any(a => a.UserId == u.Id)
                    && !db.AccountExpiryMarks.Any(m => m.UserId == u.Id
                        && m.Kind == AccountExpiryMark.ProviderNoticed && m.EndDate == u.AccountEndDate))
                .OrderBy(u => u.Id)
                .Select(u => new DailyJobItem(u.Id, u.Id)),
            ct);
    }

    public Task<RoleAssignment?> FindProviderAssignmentAsync(Guid userId, CancellationToken ct) =>
        db.RoleAssignments
            .MakingProvider(db.Users)
            .Where(a => a.UserId == userId)
            .OrderBy(a => a.RevokedAt != null)
            .ThenByDescending(a => a.EndDate == null)
            .ThenByDescending(a => a.EndDate)
            .ThenBy(a => a.Id)
            .FirstOrDefaultAsync(ct);

    public Task<bool> IsMarkedAsync(Guid userId, string kind, DateOnly endDate, CancellationToken ct) =>
        db.AccountExpiryMarks.AnyAsync(m => m.UserId == userId && m.Kind == kind && m.EndDate == endDate, ct);

    public void Add(AccountExpiryMark mark) => db.AccountExpiryMarks.Add(mark);

    public Task<RoleAssignment?> FindAssignmentAsync(Guid assignmentId, CancellationToken ct) =>
        db.RoleAssignments.SingleOrDefaultAsync(a => a.Id == assignmentId, ct);

    private static async Task<IReadOnlyList<DailyJobItem>> BatchAsync(
        IQueryable<DailyJobItem> items, CancellationToken ct) =>
        await items.Take(DailyJob.BatchSize).ToListAsync(ct).ConfigureAwait(false);
}
