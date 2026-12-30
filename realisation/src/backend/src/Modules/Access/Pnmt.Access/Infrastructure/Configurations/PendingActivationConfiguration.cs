using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pnmt.Access.Domain.Users;

namespace Pnmt.Access.Infrastructure.Configurations;

internal sealed class PendingActivationConfiguration : IEntityTypeConfiguration<PendingActivation>
{
    public void Configure(EntityTypeBuilder<PendingActivation> builder)
    {
        builder.ToTable("pending_activation");
        builder.HasKey(p => p.UserId).HasName("pk_pending_activation");
        builder.Property(p => p.UserId).ValueGeneratedNever();
        builder.HasOne<UserProfile>().WithOne().HasForeignKey<PendingActivation>(p => p.UserId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_pending_activation_user");
    }
}
