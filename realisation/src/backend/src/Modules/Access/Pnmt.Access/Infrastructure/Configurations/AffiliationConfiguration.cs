using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pnmt.Access.Domain.Affiliations;
using Pnmt.Access.Domain.Users;

namespace Pnmt.Access.Infrastructure.Configurations;

internal sealed class AffiliationConfiguration : IEntityTypeConfiguration<Affiliation>
{
    public void Configure(EntityTypeBuilder<Affiliation> builder)
    {
        builder.ToTable("affiliation", table =>
        {
            table.HasCheckConstraint("ck_affiliation_status", Codes.In<AffiliationStatus>("status"));
            table.HasCheckConstraint("ck_affiliation_source", Codes.In<AffiliationSource>("source"));
        });
        builder.HasKey(a => a.Id).HasName("pk_affiliation");
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Status).HasCode();
        builder.Property(a => a.Source).HasCode();
        builder.Property(a => a.EndDateBroughtForward).HasDefaultValue(false);
        builder.HasOne<UserProfile>().WithMany().HasForeignKey(a => a.UserId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_affiliation_user");
        builder.HasIndex(a => a.UserId).HasDatabaseName("ix_aff_user");
    }
}
