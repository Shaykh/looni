using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pnmt.Organization.Domain.Settings;

namespace Pnmt.Organization.Infrastructure.Configurations;

internal sealed class EmailDomainConfiguration : IEntityTypeConfiguration<EmailDomain>
{
    public void Configure(EntityTypeBuilder<EmailDomain> builder)
    {
        builder.ToTable("institution_email_domain");
        builder.HasKey(d => d.Domain).HasName(OrganizationConstraints.EmailDomain);
        builder.Property(d => d.Domain).HasMaxLength(EmailDomainName.MaxLength).ValueGeneratedNever();
        builder.HasIndex(d => d.InstitutionId).HasDatabaseName("ix_institution_email_domain_institution");
    }
}
