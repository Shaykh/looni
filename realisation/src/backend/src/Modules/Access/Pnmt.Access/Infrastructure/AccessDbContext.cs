using Microsoft.EntityFrameworkCore;
using Pnmt.Access.Domain.Affiliations;
using Pnmt.Access.Domain.Roles;
using Pnmt.Access.Domain.Users;
using Pnmt.Infrastructure.Common.Persistence;
using Pnmt.Infrastructure.Common.Scheduling;

namespace Pnmt.Access.Infrastructure;

/// <summary>Schéma <c>access</c> (DAT §8.2), et la vue des descendants d'unités en lecture seule (DAT §12).</summary>
public sealed class AccessDbContext(DbContextOptions<AccessDbContext> options) : DbContext(options)
{
    public DbSet<UserProfile> Users => Set<UserProfile>();

    public DbSet<RoleAssignment> RoleAssignments => Set<RoleAssignment>();

    public DbSet<PendingActivation> PendingActivations => Set<PendingActivation>();

    public DbSet<AccountExpiryMark> AccountExpiryMarks => Set<AccountExpiryMark>();

    public DbSet<Affiliation> Affiliations => Set<Affiliation>();

    public DbSet<AffiliationRequest> AffiliationRequests => Set<AffiliationRequest>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.HasDefaultSchema(AccessModule.Name);
        modelBuilder.HasPostgresExtension("citext");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AccessDbContext).Assembly);
        modelBuilder.MapUnitDescendants();
        modelBuilder.MapScheduledJobs();
    }
}
