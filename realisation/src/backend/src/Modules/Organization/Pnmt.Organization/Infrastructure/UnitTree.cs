using Microsoft.EntityFrameworkCore;
using Pnmt.Organization.Application.Units;
using Pnmt.Organization.Domain;
using Pnmt.Organization.Domain.Units;
using Pnmt.SharedKernel;

namespace Pnmt.Organization.Infrastructure;

/// <inheritdoc cref="IUnitTree"/>
public sealed class UnitTree(OrganizationDbContext db, TimeProvider clock) : IUnitTree
{
    // Verrou consultatif de transaction : les écritures de l'arbre s'exécutent une par une. En READ COMMITTED,
    // les lectures faites après son obtention voient l'arbre laissé par la transaction précédente.
    public async Task LockAsync(CancellationToken ct = default)
    {
        EnsureTransaction();
        await db.Database
            .ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended('organization.unit_tree', 0))", ct)
            .ConfigureAwait(false);
    }

    public async Task<Result<OrganizationUnit>> CreateInstitutionAsync(NewInstitution definition, CancellationToken ct = default)
    {
        await LockAsync(ct).ConfigureAwait(false);

        var created = OrganizationUnit.CreateInstitution(definition, clock.GetUtcNow());
        if (created.IsSuccess)
        {
            await AddAsync(created.Value, ct).ConfigureAwait(false);
        }

        return created;
    }

    public async Task<Result<OrganizationUnit>> CreateChildAsync(Guid parentId, NewUnit definition, CancellationToken ct = default)
    {
        await LockAsync(ct).ConfigureAwait(false);

        var parent = await FindParentAsync(parentId, ct).ConfigureAwait(false);
        if (parent is null)
        {
            return OrganizationErrors.UnitNotFound;
        }

        var created = OrganizationUnit.CreateChild(parent, definition, clock.GetUtcNow());
        if (created.IsSuccess)
        {
            await AddAsync(created.Value, ct).ConfigureAwait(false);
        }

        return created;
    }

    public async Task<Result<UnitChangeSet>> UpdateAsync(
        Guid unitId, UnitUpdate update, Guid? changedBy, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(update);
        await LockAsync(ct).ConfigureAwait(false);

        var unit = await db.Units.SingleOrDefaultAsync(u => u.Id == unitId, ct).ConfigureAwait(false);
        if (unit is null)
        {
            return OrganizationErrors.UnitNotFound;
        }

        var targetId = update.ParentId ?? unit.ParentId;
        var parent = targetId is { } id ? await FindParentAsync(id, ct).ConfigureAwait(false) : null;
        var isDescendant = targetId is { } target
            && await db.Closure.AnyAsync(c => c.AncestorId == unitId && c.DescendantId == target, ct).ConfigureAwait(false);
        var hasActiveChildren = await db.Units.AnyAsync(u => u.ParentId == unitId && u.Active, ct).ConfigureAwait(false);

        var result = unit.Update(
            update, new UnitTreeFacts(parent, isDescendant, hasActiveChildren), changedBy, clock.GetUtcNow());
        if (result.IsFailure)
        {
            return result;
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        if (result.Value.IsMove)
        {
            await MoveSubtreeAsync(unit, ct).ConfigureAwait(false);
        }

        return result;
    }

    private void EnsureTransaction()
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("The unit tree can only be written inside a database transaction.");
        }
    }

    private async Task<UnitParent?> FindParentAsync(Guid id, CancellationToken ct)
    {
        // Sans suivi : une copie déjà chargée avant le verrou ne serait pas rafraîchie.
        var parent = await db.Units.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id, ct).ConfigureAwait(false);
        return parent?.AsParent();
    }

    private async Task AddAsync(OrganizationUnit unit, CancellationToken ct)
    {
        db.Units.Add(unit);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO organization.unit_closure (ancestor_id, descendant_id, depth)
            SELECT ancestor_id, {unit.Id}, depth + 1 FROM organization.unit_closure WHERE descendant_id = {unit.ParentId}
            UNION ALL
            SELECT {unit.Id}, {unit.Id}, 0
            """,
            ct).ConfigureAwait(false);
    }

    private async Task MoveSubtreeAsync(OrganizationUnit unit, CancellationToken ct)
    {
        // Liens entre le sous-arbre et ses anciens ancêtres, puis avec les nouveaux.
        await db.Database.ExecuteSqlAsync(
            $"""
            DELETE FROM organization.unit_closure
            WHERE descendant_id IN (SELECT descendant_id FROM organization.unit_closure WHERE ancestor_id = {unit.Id})
              AND ancestor_id NOT IN (SELECT descendant_id FROM organization.unit_closure WHERE ancestor_id = {unit.Id})
            """,
            ct).ConfigureAwait(false);
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO organization.unit_closure (ancestor_id, descendant_id, depth)
            SELECT above.ancestor_id, below.descendant_id, above.depth + below.depth + 1
            FROM organization.unit_closure AS above
            CROSS JOIN organization.unit_closure AS below
            WHERE above.descendant_id = {unit.ParentId} AND below.ancestor_id = {unit.Id}
            """,
            ct).ConfigureAwait(false);
        await db.Database.ExecuteSqlAsync(
            $"""
            UPDATE organization.unit SET institution_id = {unit.InstitutionId}, updated_at = {unit.UpdatedAt}
            WHERE institution_id <> {unit.InstitutionId}
              AND id IN (SELECT descendant_id FROM organization.unit_closure WHERE ancestor_id = {unit.Id})
            """,
            ct).ConfigureAwait(false);
    }
}
