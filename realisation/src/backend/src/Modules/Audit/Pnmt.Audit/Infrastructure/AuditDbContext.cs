using Microsoft.EntityFrameworkCore;
using Pnmt.Audit.Domain;
using Pnmt.Infrastructure.Common.Scheduling;

namespace Pnmt.Audit.Infrastructure;

public sealed class AuditDbContext(DbContextOptions<AuditDbContext> options) : DbContext(options)
{
    public DbSet<AuditEntry> Entries => Set<AuditEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.HasDefaultSchema(AuditModule.Name);
        modelBuilder.MapScheduledJobs();
        modelBuilder.Entity<AuditEntry>(entry =>
        {
            // La table est partitionnée : sa création est écrite en SQL dans la migration.
            entry.ToTable("audit_entry");
            entry.HasKey(e => new { e.Id, e.OccurredAt });
            entry.Property(e => e.Id).ValueGeneratedNever();
            entry.Property(e => e.Before).HasColumnType("jsonb");
            entry.Property(e => e.After).HasColumnType("jsonb");
        });
    }
}
