using Microsoft.EntityFrameworkCore;
using Pnmt.Organization.Application.Disciplines;
using Pnmt.Organization.Domain.Disciplines;

namespace Pnmt.Organization.Infrastructure;

/// <inheritdoc cref="IDisciplineStore"/>
public sealed class DisciplineStore(OrganizationDbContext db) : IDisciplineStore
{
    public Task<Discipline?> FindAsync(Guid disciplineId, CancellationToken ct = default) =>
        db.Disciplines.SingleOrDefaultAsync(d => d.Id == disciplineId, ct);

    public async Task<IReadOnlyList<Discipline>> ListAsync(bool activeOnly, CancellationToken ct = default) =>
        await db.Disciplines.AsNoTracking()
            .Where(d => d.Active || !activeOnly)
            .OrderBy(d => d.Code)
            .ThenBy(d => d.Id)
            .ToListAsync(ct)
            .ConfigureAwait(false);

    public void Add(Discipline discipline) => db.Disciplines.Add(discipline);
}
