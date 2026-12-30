using Microsoft.EntityFrameworkCore;
using Pnmt.Organization.Application.Settings;
using Pnmt.Organization.Domain.Settings;

namespace Pnmt.Organization.Infrastructure;

/// <inheritdoc cref="IInstitutionSettingsStore"/>
public sealed class InstitutionSettingsStore(OrganizationDbContext db) : IInstitutionSettingsStore
{
    public Task<InstitutionSettings?> FindAsync(Guid institutionId, CancellationToken ct = default) =>
        db.Settings.Include(s => s.EmailDomains).SingleOrDefaultAsync(s => s.Id == institutionId, ct);

    public void Add(InstitutionSettings settings) => db.Settings.Add(settings);

    public Task SaveAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
