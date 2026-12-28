using Pnmt.Access.Application.Identity;
using Pnmt.Access.Application.Users;
using Pnmt.Access.Domain.Users;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Jobs;

public static class SyncExpiredAccountHandler
{
    public static async Task<Result<ExpiredAccount>> Handle(
        SyncExpiredAccountCommand command,
        IUserAccounts accounts,
        IExpiryStore store,
        IIdentitySync sync,
        IAuditContext audit,
        TimeProvider clock,
        CancellationToken ct)
    {
        audit.SetResource("user", command.UserId);
        await accounts.LockNationalAdminsAsync(ct).ConfigureAwait(false);

        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var user = await accounts.FindAsync(command.UserId, ct).ConfigureAwait(false);
        if (user is null
            || user.Status == UserStatus.Disabled
            || user.AccountEndDate is not { } end
            || end > today
            || await store.IsMarkedAsync(user.Id, AccountExpiryMark.IdentitySynced, end, ct).ConfigureAwait(false)
            || await accounts.IsProviderAsync(user.Id, ct).ConfigureAwait(false))
        {
            return new ExpiredAccount(null);
        }

        store.Add(new AccountExpiryMark(user.Id, AccountExpiryMark.IdentitySynced, end));
        audit.SetAfter(new { status = user.Status, user.AccountEndDate });
        await sync.RequestAsync(user.Id).ConfigureAwait(false);

        return new ExpiredAccount(user.ExternalId);
    }
}
