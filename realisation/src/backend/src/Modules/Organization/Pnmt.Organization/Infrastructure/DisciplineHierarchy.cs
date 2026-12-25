using Microsoft.EntityFrameworkCore;
using Pnmt.Organization.Application.Disciplines;
using Pnmt.Organization.Domain.Disciplines;

namespace Pnmt.Organization.Infrastructure;

/// <inheritdoc cref="IDisciplineHierarchy"/>
public sealed class DisciplineHierarchy(OrganizationDbContext db) : IDisciplineHierarchy
{
    public async Task<DisciplineParent?> LockAndFindParentAsync(Guid parentId, CancellationToken ct = default)
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("The discipline hierarchy can only be locked inside a database transaction.");
        }

        await db.Database
            .ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended('organization.discipline_tree', 0))", ct)
            .ConfigureAwait(false);

        // UNION (et non UNION ALL) : la requête se termine même sur des données déjà cycliques.
        var chain = await db.Database
            .SqlQuery<Guid>(
                $"""
                WITH RECURSIVE chain (id, parent_id) AS (
                    SELECT id, parent_id FROM organization.discipline WHERE id = {parentId}
                    UNION
                    SELECT d.id, d.parent_id FROM organization.discipline AS d JOIN chain AS c ON d.id = c.parent_id
                )
                SELECT id AS "Value" FROM chain
                """)
            .ToListAsync(ct)
            .ConfigureAwait(false);

        return chain.Count == 0 ? null : new DisciplineParent(parentId, [.. chain.Where(id => id != parentId)]);
    }
}
