using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Users;

public static class ListUsersHandler
{
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 100;

    public static async Task<Result<UserPage>> Handle(
        ListUsersQuery query, IUserDirectory directory, CancellationToken ct)
    {
        // Le contrat ne déclare pas de 400 : une valeur hors bornes est ramenée dans les bornes.
        var page = Math.Max(query.Page ?? 1, 1);
        var pageSize = Math.Clamp(query.PageSize ?? DefaultPageSize, 1, MaxPageSize);
        return await directory.ListAsync(query.Filter, page, pageSize, ct).ConfigureAwait(false);
    }
}
