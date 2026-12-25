using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pnmt.Access.Contracts;

namespace Pnmt.Access.Infrastructure;

/// <inheritdoc cref="IAccessModule"/>
/// <remarks>Singleton qui ouvre sa propre portée à chaque appel (Guide A4).</remarks>
public sealed class AccessModuleFacade(IServiceScopeFactory scopes) : IAccessModule
{
    public async Task<IReadOnlyDictionary<Guid, string>> GetUserDisplayNamesAsync(
        IReadOnlyCollection<Guid> userIds, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(userIds);

        var scope = scopes.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            return await scope.ServiceProvider.GetRequiredService<AccessDbContext>().Users
                .Where(u => userIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct)
                .ConfigureAwait(false);
        }
    }
}
