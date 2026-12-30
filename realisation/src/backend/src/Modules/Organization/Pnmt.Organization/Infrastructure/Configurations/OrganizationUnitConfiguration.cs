using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pnmt.Organization.Domain.Units;

namespace Pnmt.Organization.Infrastructure.Configurations;

/// <remarks>
/// Les index uniques sur <c>lower(...)</c> parmi les unités actives (<see cref="OrganizationConstraints"/>) sont
/// créés en SQL par la migration : EF ne décrit pas les index sur expression.
/// </remarks>
internal sealed class OrganizationUnitConfiguration : IEntityTypeConfiguration<OrganizationUnit>
{
    public void Configure(EntityTypeBuilder<OrganizationUnit> builder)
    {
        builder.ToTable("unit");
        builder.HasKey(u => u.Id).HasName("pk_unit");
        builder.Property(u => u.Id).ValueGeneratedNever();
        builder.Property(u => u.Type).HasConversion(type => type.ToCode(), code => UnitTypeCodes.Parse(code)).HasMaxLength(20);
        builder.Property(u => u.Name).HasMaxLength(OrganizationUnit.NameMaxLength);
        builder.Property(u => u.Acronym).HasMaxLength(OrganizationUnit.AcronymMaxLength);
        builder.Property(u => u.Sector).HasConversion(sector => sector!.Value.ToCode(), code => SectorCodes.Parse(code)).HasMaxLength(10);
        builder.Property(u => u.City).HasMaxLength(OrganizationUnit.CityMaxLength);
        builder.Property(u => u.Website).HasMaxLength(OrganizationUnit.WebsiteMaxLength);
        builder.Property(u => u.Version).IsRowVersion();
        builder.Ignore(u => u.IsRoot);
        builder.Ignore(u => u.DomainEvents);

        builder.HasOne<OrganizationUnit>().WithMany().HasForeignKey(u => u.ParentId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_unit_parent");
        builder.HasIndex(u => u.ParentId).HasDatabaseName("ix_unit_parent");
        builder.HasIndex(u => u.InstitutionId).HasDatabaseName("ix_unit_institution");

        builder.HasMany(u => u.History).WithOne().HasForeignKey(h => h.UnitId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_unit_history_unit");
        builder.Navigation(u => u.History).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
