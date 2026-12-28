using Pnmt.Access.Domain;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Users;

public static class GetUserHandler
{
    public static async Task<Result<UserDto>> Handle(
        GetUserQuery query, IUserDirectory directory, CancellationToken ct)
    {
        var user = await directory.FindAsync(query.UserId, ct).ConfigureAwait(false);
        return user is null ? AccessErrors.UserNotFound : user;
    }
}
