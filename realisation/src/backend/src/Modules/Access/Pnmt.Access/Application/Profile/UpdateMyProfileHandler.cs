using System.Text.Json;
using FluentValidation;
using Pnmt.Access.Application.Users;
using Pnmt.Access.Domain;
using Pnmt.Access.Domain.Users;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Profile;

public static class UpdateMyProfileHandler
{
    public static async Task<Result<UpdatedAccount>> Handle(
        UpdateMyProfileCommand command,
        IUserAccounts accounts,
        ICurrentUser user,
        IAuditContext audit,
        TimeProvider clock,
        CancellationToken ct)
    {
        var userId = user.UserId!.Value;
        audit.SetResource("user", userId);
        var profile = await accounts.FindAsync(userId, ct).ConfigureAwait(false);
        if (profile is null)
        {
            return AccessErrors.UserNotFound;
        }

        var preferences = NotificationPreferencesJson.Read(profile.NotificationPrefs);
        var updated = new NotificationPreferences(command.Email ?? preferences.Email, command.InApp ?? preferences.InApp);
        var renamed = command.DisplayName is { } name
            && !string.Equals(name.Trim(), profile.DisplayName, StringComparison.Ordinal);
        audit.SetBefore(new { notificationPreferences = preferences });
        if (renamed)
        {
            profile.Rename(command.DisplayName!);
        }

        if (updated != preferences)
        {
            profile.SetNotificationPreferences(NotificationPreferencesJson.Write(updated));
        }

        if (renamed || updated != preferences)
        {
            profile.Touch(clock.GetUtcNow());
        }

        audit.SetAfter(new { notificationPreferences = updated, displayNameChanged = renamed });
        return new UpdatedAccount(profile.ExternalId);
    }
}
