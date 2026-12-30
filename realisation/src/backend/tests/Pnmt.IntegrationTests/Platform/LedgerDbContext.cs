using Microsoft.EntityFrameworkCore;

namespace Pnmt.IntegrationTests.Platform;

/// <summary>Contexte de module fictif, enregistré comme le ferait un <c>AddXxxModule</c>.</summary>
public sealed class LedgerDbContext(DbContextOptions<LedgerDbContext> options) : DbContext(options)
{
    public const string Schema = "testledger";
    public const string UniqueCodeIndex = "ux_ledger_entry_code";

    public DbSet<LedgerEntry> Entries => Set<LedgerEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<LedgerEntry>(entry =>
        {
            entry.ToTable("ledger_entry");
            entry.Property(e => e.Id).ValueGeneratedNever();
            entry.HasIndex(e => e.Code).IsUnique().HasDatabaseName(UniqueCodeIndex);
        });
    }
}
