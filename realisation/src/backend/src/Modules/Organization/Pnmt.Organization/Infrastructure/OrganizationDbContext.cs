using Microsoft.EntityFrameworkCore;
using Pnmt.Organization.Domain.Disciplines;
using Pnmt.Organization.Domain.Settings;
using Pnmt.Organization.Domain.Units;

namespace Pnmt.Organization.Infrastructure;

/// <summary>Schéma <c>organization</c> (DAT §8.1).</summary>
public sealed class OrganizationDbContext(DbContextOptions<OrganizationDbContext> options) : DbContext(options)
{
    public DbSet<OrganizationUnit> Units => Set<OrganizationUnit>();

    /// <summary>Lecture seule : la fermeture est écrite en SQL par <see cref="UnitTree"/>.</summary>
    public DbSet<UnitClosure> Closure => Set<UnitClosure>();

    public DbSet<UnitHistoryEntry> History => Set<UnitHistoryEntry>();

    public DbSet<InstitutionSettings> Settings => Set<InstitutionSettings>();

    public DbSet<EmailDomain> EmailDomains => Set<EmailDomain>();

    public DbSet<Discipline> Disciplines => Set<Discipline>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.HasDefaultSchema(OrganizationModule.Name);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OrganizationDbContext).Assembly);
    }
}
