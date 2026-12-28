using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pnmt.Access.Application.Profile;
using Pnmt.Access.Contracts;
using Pnmt.Access.Domain.Affiliations;
using Pnmt.Access.Domain.Users;
using Pnmt.Infrastructure.Common.Security;

namespace Pnmt.Access.Infrastructure;

/// <inheritdoc cref="IAccessModule"/>
/// <remarks>Singleton qui ouvre sa propre portée à chaque appel (Guide A4).</remarks>
public sealed class AccessModuleFacade(IServiceScopeFactory scopes, TimeProvider clock) : IAccessModule
{
    public Task<IReadOnlyDictionary<Guid, string>> GetUserDisplayNamesAsync(
        IReadOnlyCollection<Guid> userIds, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(userIds);

        return QueryAsync<IReadOnlyDictionary<Guid, string>>(async db => await db.Users
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct)
            .ConfigureAwait(false));
    }

    public Task<AccountContact?> GetContactAsync(Guid userId, CancellationToken ct = default) =>
        QueryAsync<AccountContact?>(async db =>
        {
            var account = await db.Users
                .Where(u => u.Id == userId)
                .Select(u => new { u.Email, u.DisplayName, u.NotificationPrefs })
                .SingleOrDefaultAsync(ct)
                .ConfigureAwait(false);
            return account is null
                ? null
                : new AccountContact(
                    account.Email,
                    account.DisplayName,
                    NotificationPreferencesJson.Read(account.NotificationPrefs).Email);
        });

    public Task<IReadOnlyList<Guid>> GetInstitutionAdminIdsAsync(Guid institutionId, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

        // Mêmes conditions que RoleAssignment.IsActiveOn et UserProfile.IsUsableOn, traduites en SQL.
        return QueryAsync<IReadOnlyList<Guid>>(async db => await db.RoleAssignments
            .Where(a => a.Role == Role.InstitutionAdmin && a.ScopeUnitId == institutionId
                && a.RevokedAt == null && (a.EndDate == null || a.EndDate >= today)
                && db.Users.Any(u => u.Id == a.UserId && u.Status == UserStatus.Active
                    && (u.AccountEndDate == null || u.AccountEndDate > today)))
            .Select(a => a.UserId)
            .Distinct()
            .ToListAsync(ct)
            .ConfigureAwait(false));
    }

    public Task<AffiliationDecision?> GetAffiliationDecisionAsync(Guid requestId, CancellationToken ct = default) =>
        QueryAsync(db => db.AffiliationRequests
            .Where(r => r.Id == requestId && r.Status != AffiliationRequestStatus.Pending)
            .Select(r => new AffiliationDecision(r.Reason))
            .SingleOrDefaultAsync(ct));

    private async Task<T> QueryAsync<T>(Func<AccessDbContext, Task<T>> query)
    {
        var scope = scopes.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            return await query(scope.ServiceProvider.GetRequiredService<AccessDbContext>()).ConfigureAwait(false);
        }
    }
}
