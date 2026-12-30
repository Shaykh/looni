using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pnmt.Organization.Domain.Units;

namespace Pnmt.Organization.Infrastructure.Configurations;

internal sealed class UnitHistoryEntryConfiguration : IEntityTypeConfiguration<UnitHistoryEntry>
{
    public void Configure(EntityTypeBuilder<UnitHistoryEntry> builder)
    {
        builder.ToTable("unit_history");
        builder.HasKey(h => h.Id).HasName("pk_unit_history");
        builder.Property(h => h.Id).ValueGeneratedNever();
        builder.Property(h => h.ChangedAt);
        builder.Property(h => h.ChangedBy);
        builder.Property(h => h.Change).HasJsonColumn();
        builder.Property(h => h.Reason).HasMaxLength(OrganizationUnit.ReasonMaxLength);
        builder.HasIndex(h => h.UnitId).HasDatabaseName("ix_history_unit");
    }
}
