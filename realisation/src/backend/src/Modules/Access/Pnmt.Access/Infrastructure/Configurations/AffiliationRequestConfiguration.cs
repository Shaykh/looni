using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pnmt.Access.Domain.Affiliations;
using Pnmt.Access.Domain.Users;

namespace Pnmt.Access.Infrastructure.Configurations;

internal sealed class AffiliationRequestConfiguration : IEntityTypeConfiguration<AffiliationRequest>
{
    public void Configure(EntityTypeBuilder<AffiliationRequest> builder)
    {
        builder.ToTable("affiliation_request", table =>
        {
            table.HasCheckConstraint(
                "ck_affiliation_request_affiliation_status", Codes.In<AffiliationStatus>("affiliation_status"));
            table.HasCheckConstraint("ck_affiliation_request_status", Codes.In<AffiliationRequestStatus>("status"));
        });
        builder.HasKey(r => r.Id).HasName("pk_affiliation_request");
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.AffiliationStatus).HasCode();
        builder.Property(r => r.Status).HasCode();
        builder.Property(r => r.Comment).HasMaxLength(AffiliationRequest.CommentMaxLength);
        builder.Property(r => r.Reason).HasMaxLength(AffiliationRequest.ReasonMaxLength);
        builder.Ignore(r => r.DomainEvents);
        builder.HasOne<UserProfile>().WithMany().HasForeignKey(r => r.UserId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_affiliation_request_user");
        builder.HasIndex(r => new { r.InstitutionId, r.Status }).HasDatabaseName("ix_afr_institution_status");
        builder.HasIndex(r => new { r.UserId, r.InstitutionId })
            .IsUnique()
            .HasFilter("status = 'pending'")
            .HasDatabaseName(AccessConstraints.PendingAffiliationRequest);
    }
}
