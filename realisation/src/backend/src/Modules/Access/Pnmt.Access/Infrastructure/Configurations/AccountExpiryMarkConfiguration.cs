using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pnmt.Access.Domain.Users;

namespace Pnmt.Access.Infrastructure.Configurations;

internal sealed class AccountExpiryMarkConfiguration : IEntityTypeConfiguration<AccountExpiryMark>
{
    public void Configure(EntityTypeBuilder<AccountExpiryMark> builder)
    {
        builder.ToTable("account_expiry_mark");
        builder.HasKey(m => new { m.UserId, m.Kind, m.EndDate }).HasName("pk_account_expiry_mark");
        builder.Property(m => m.Kind).HasMaxLength(AccountExpiryMark.KindMaxLength);
        builder.HasOne<UserProfile>().WithMany().HasForeignKey(m => m.UserId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_account_expiry_mark_user");
    }
}
