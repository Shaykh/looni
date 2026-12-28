using Pnmt.Access.Domain;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Profile;

public static class GetMyProfileHandler
{
    public static async Task<Result<MyProfileDto>> Handle(
        GetMyProfileQuery query, IMyProfileReader profiles, ICurrentUser user, CancellationToken ct)
    {
        var profile = await profiles.FindAsync(user.UserId!.Value, ct).ConfigureAwait(false);
        return profile is null ? AccessErrors.UserNotFound : profile;
    }
}
