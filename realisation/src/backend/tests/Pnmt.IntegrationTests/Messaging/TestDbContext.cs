using Microsoft.EntityFrameworkCore;

namespace Pnmt.IntegrationTests.Messaging;

/// <summary>DbContext de test tenant lieu de module métier (schéma <c>testmodule</c>).</summary>
public sealed class TestDbContext(DbContextOptions<TestDbContext> options) : DbContext(options)
{
    public DbSet<Sample> Samples => Set<Sample>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.Entity<Sample>(sample =>
        {
            sample.ToTable("sample", "testmodule");
            sample.HasKey(s => s.Id);
            sample.Property(s => s.Id).HasColumnName("id").ValueGeneratedNever();
            sample.Property(s => s.Label).HasColumnName("label");
        });
    }
}
