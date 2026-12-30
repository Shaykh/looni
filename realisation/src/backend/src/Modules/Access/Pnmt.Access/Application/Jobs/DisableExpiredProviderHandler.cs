using Pnmt.Access.Application.Identity;
using Pnmt.Access.Application.Users;
using Pnmt.Access.Domain.Users;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Jobs;

public static class DisableExpiredProviderHandler
{
    public static async Task<Result<ExpiredAccount>> Handle(
        DisableExpiredProviderCommand command,
        IUserAccounts accounts,
        IIdentitySync sync,
        IAuditContext audit,
        TimeProvider clock,
        CancellationToken ct)
    {
        audit.SetResource("user", command.UserId);

        // Le verrou de updateUser et assignRole : la date de fin ne change pas entre la lecture et l'écriture.
        await accounts.LockNationalAdminsAsync(ct).ConfigureAwait(false);

        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var user = await accounts.FindAsync(command.UserId, ct).ConfigureAwait(false);
        if (user is null
            || user.Status == UserStatus.Disabled
            || user.AccountEndDate is not { } end
            || end > today
            || !await accounts.IsProviderAsync(user.Id, ct).ConfigureAwait(false))
        {
            return new ExpiredAccount(null);
        }

        audit.SetBefore(new { status = user.Status, user.StatusLiftableByInstitution, user.AccountEndDate });
        // Arrêt non levable par un administrateur d'établissement (RG-018).
        user.ChangeStatus(UserStatus.Disabled);
        user.Touch(now);
        audit.SetAfter(new { status = user.Status, user.StatusLiftableByInstitution, user.AccountEndDate });
        await sync.RequestAsync(user.Id).ConfigureAwait(false);

        return new ExpiredAccount(user.ExternalId);
    }
}
