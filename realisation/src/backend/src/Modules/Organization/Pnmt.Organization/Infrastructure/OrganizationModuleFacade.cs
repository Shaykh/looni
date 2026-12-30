using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pnmt.Organization.Contracts;
using Pnmt.Organization.Domain.Settings;
using Pnmt.Organization.Domain.Units;

namespace Pnmt.Organization.Infrastructure;

/// <inheritdoc cref="IOrganizationModule"/>
/// <remarks>
/// Singleton qui ouvre sa propre portée à chaque appel : un handler d'un autre module dépendrait sinon de deux
/// <c>DbContext</c>, et Wolverine ne saurait plus lequel porte sa transaction.
/// </remarks>
public sealed class OrganizationModuleFacade(IServiceScopeFactory scopes) : IOrganizationModule
{
    public Task<OrganizationUnitSummary?> GetUnitAsync(Guid unitId, CancellationToken ct = default) =>
        QueryAsync<OrganizationUnitSummary?>(async db =>
        {
            var unit = await db.Units.AsNoTracking().SingleOrDefaultAsync(u => u.Id == unitId, ct).ConfigureAwait(false);
            return unit is null
                ? null
                : new OrganizationUnitSummary(
                    unit.Id, unit.ParentId, unit.InstitutionId, unit.Type.ToCode(), unit.Name, unit.Acronym, unit.Active);
        });

    public Task<IReadOnlyDictionary<Guid, string>> GetUnitNamesAsync(
        IReadOnlyCollection<Guid> unitIds, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(unitIds);

        return QueryAsync<IReadOnlyDictionary<Guid, string>>(async db => await db.Units
            .Where(u => unitIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Name, ct)
            .ConfigureAwait(false));
    }

    public Task<IReadOnlyDictionary<Guid, Guid>> GetInstitutionIdsAsync(
        IReadOnlyCollection<Guid> unitIds, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(unitIds);

        return QueryAsync<IReadOnlyDictionary<Guid, Guid>>(async db => await db.Units
            .Where(u => unitIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.InstitutionId, ct)
            .ConfigureAwait(false));
    }

    public Task<bool> IsAncestorOrSelfAsync(Guid ancestorId, Guid unitId, CancellationToken ct = default) =>
        QueryAsync(db => db.Closure.AnyAsync(c => c.AncestorId == ancestorId && c.DescendantId == unitId, ct));

    public Task<Guid?> FindInstitutionByEmailDomainAsync(string domain, CancellationToken ct = default)
    {
        var normalized = EmailDomainName.Normalize(domain);

        return QueryAsync(db => db.EmailDomains
            .Where(d => d.Domain == normalized && db.Units.Any(u => u.Id == d.InstitutionId && u.Active))
            .Select(d => (Guid?)d.InstitutionId)
            .SingleOrDefaultAsync(ct));
    }

    public Task<bool> IsActiveInstitutionAsync(Guid institutionId, CancellationToken ct = default) =>
        QueryAsync(db => db.Units.AnyAsync(u => u.Id == institutionId && u.ParentId == null && u.Active, ct));

    private async Task<T> QueryAsync<T>(Func<OrganizationDbContext, Task<T>> query)
    {
        var scope = scopes.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            return await query(scope.ServiceProvider.GetRequiredService<OrganizationDbContext>()).ConfigureAwait(false);
        }
    }
}
