using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pnmt.Organization.Domain.Settings;
using Pnmt.Organization.Domain.Units;

namespace Pnmt.Organization.Infrastructure.Configurations;

internal sealed class InstitutionSettingsConfiguration : IEntityTypeConfiguration<InstitutionSettings>
{
    public void Configure(EntityTypeBuilder<InstitutionSettings> builder)
    {
        builder.ToTable("institution_settings");
        builder.HasKey(s => s.Id).HasName("pk_institution_settings");
        builder.Property(s => s.Id).HasColumnName("institution_id").ValueGeneratedNever();
        builder.Property(s => s.ValidationLevels).HasJsonColumn();
        builder.Property(s => s.DefaultAccessPolicy).HasJsonColumn();
        builder.PrimitiveCollection(s => s.AdditionalRequiredFields).HasColumnType("text[]");
        builder.Property(s => s.Version).IsRowVersion();
        builder.Ignore(s => s.DomainEvents);

        builder.HasOne<OrganizationUnit>().WithOne().HasForeignKey<InstitutionSettings>(s => s.Id)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_institution_settings_institution");
        builder.HasMany(s => s.EmailDomains).WithOne().HasForeignKey(d => d.InstitutionId)
            .OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_institution_email_domain_settings");
        builder.Navigation(s => s.EmailDomains).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
