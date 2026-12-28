using Microsoft.EntityFrameworkCore;
using Pnmt.Organization.Application.Units;
using Pnmt.Organization.Domain.Units;

namespace Pnmt.Organization.Infrastructure;

/// <inheritdoc cref="IUnitStore"/>
public sealed class UnitStore(OrganizationDbContext db) : IUnitStore
{
    private const string Escape = "\\";

    public Task<OrganizationUnit?> FindAsync(Guid unitId, CancellationToken ct = default) =>
        db.Units.SingleOrDefaultAsync(u => u.Id == unitId, ct);

    public async Task<IReadOnlyList<OrganizationUnit>> ListAsync(UnitFilter filter, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(filter);

        var query = db.Units.AsNoTracking();
        if (filter.ParentId is { } parentId)
        {
            query = query.Where(u => u.ParentId == parentId);
        }

        if (filter.RootsOnly)
        {
            query = query.Where(u => u.ParentId == null);
        }

        if (filter.Type is { } type)
        {
            query = query.Where(u => u.Type == type);
        }

        if (!filter.IncludeInactive)
        {
            query = query.Where(u => u.Active);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var pattern = Contains(filter.Search.Trim());
            query = query.Where(u => EF.Functions.ILike(u.Name, pattern, Escape)
                || (u.Acronym != null && EF.Functions.ILike(u.Acronym, pattern, Escape)));
        }

        return await query.OrderBy(u => u.Name).ThenBy(u => u.Id).ToListAsync(ct).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<UnitHistoryEntry>> HistoryAsync(Guid unitId, CancellationToken ct = default) =>
        await db.History.AsNoTracking()
            .Where(h => h.UnitId == unitId)
            .OrderBy(h => h.ChangedAt)
            .ThenBy(h => h.Id)
            .ToListAsync(ct)
            .ConfigureAwait(false);

    public async Task<IReadOnlySet<Guid>> InstitutionUnitIdsAsync(Guid institutionId, CancellationToken ct = default) =>
        await db.Units
            .Where(u => u.InstitutionId == institutionId)
            .Select(u => u.Id)
            .ToHashSetAsync(ct)
            .ConfigureAwait(false);

    // Les caractères génériques saisis sont cherchés tels quels.
    private static string Contains(string text) => "%" + text
        .Replace(Escape, Escape + Escape, StringComparison.Ordinal)
        .Replace("%", Escape + "%", StringComparison.Ordinal)
        .Replace("_", Escape + "_", StringComparison.Ordinal) + "%";
}
