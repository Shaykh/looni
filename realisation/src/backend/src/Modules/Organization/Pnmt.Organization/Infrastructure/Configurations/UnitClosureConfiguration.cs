using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pnmt.Organization.Domain.Units;

namespace Pnmt.Organization.Infrastructure.Configurations;

internal sealed class UnitClosureConfiguration : IEntityTypeConfiguration<UnitClosure>
{
    public void Configure(EntityTypeBuilder<UnitClosure> builder)
    {
        builder.ToTable("unit_closure");
        builder.HasKey(c => new { c.AncestorId, c.DescendantId }).HasName("pk_unit_closure");
        builder.HasOne<OrganizationUnit>().WithMany().HasForeignKey(c => c.AncestorId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_unit_closure_ancestor");
        builder.HasOne<OrganizationUnit>().WithMany().HasForeignKey(c => c.DescendantId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_unit_closure_descendant");
        builder.HasIndex(c => c.DescendantId).HasDatabaseName("ix_closure_descendant");
    }
}
