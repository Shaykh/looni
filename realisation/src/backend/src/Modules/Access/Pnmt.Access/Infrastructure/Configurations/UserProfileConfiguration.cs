using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pnmt.Access.Domain.Users;

namespace Pnmt.Access.Infrastructure.Configurations;

internal sealed class UserProfileConfiguration : IEntityTypeConfiguration<UserProfile>
{
    public void Configure(EntityTypeBuilder<UserProfile> builder)
    {
        builder.ToTable("user_profile", table =>
            table.HasCheckConstraint("ck_user_profile_status", Codes.In<UserStatus>("status")));
        builder.HasKey(u => u.Id).HasName("pk_user_profile");
        builder.Property(u => u.Id).ValueGeneratedNever();
        builder.Property(u => u.ExternalId).HasMaxLength(UserProfile.ExternalIdMaxLength);
        builder.Property(u => u.Email).HasColumnType("citext");
        builder.Property(u => u.DisplayName).HasMaxLength(UserProfile.DisplayNameMaxLength);
        builder.Property(u => u.Status).HasCode();
        builder.Property(u => u.ProviderCompany).HasMaxLength(UserProfile.ProviderCompanyMaxLength);
        builder.Property(u => u.NotificationPrefs).HasColumnType("jsonb");
        builder.Property(u => u.StatusLiftableByInstitution).HasDefaultValue(false);
        builder.Property(u => u.Version).IsRowVersion();
        builder.Ignore(u => u.DomainEvents);
        builder.HasIndex(u => u.ExternalId).IsUnique().HasDatabaseName(AccessConstraints.ExternalId);
        builder.HasIndex(u => u.Email).IsUnique().HasDatabaseName(AccessConstraints.Email);
    }
}
