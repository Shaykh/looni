using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pnmt.Organization.Domain.Disciplines;

namespace Pnmt.Organization.Infrastructure.Configurations;

/// <remarks>L'index unique sur <c>lower(code)</c> est créé en SQL par la migration.</remarks>
internal sealed class DisciplineConfiguration : IEntityTypeConfiguration<Discipline>
{
    public void Configure(EntityTypeBuilder<Discipline> builder)
    {
        builder.ToTable("discipline");
        builder.HasKey(d => d.Id).HasName("pk_discipline");
        builder.Property(d => d.Id).ValueGeneratedNever();
        builder.Property(d => d.Code).HasMaxLength(Discipline.CodeMaxLength);
        builder.Property(d => d.Label).HasMaxLength(Discipline.LabelMaxLength);
        builder.Ignore(d => d.DomainEvents);
        builder.HasOne<Discipline>().WithMany().HasForeignKey(d => d.ParentId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_discipline_parent");
        builder.HasIndex(d => d.ParentId).HasDatabaseName("ix_discipline_parent");
    }
}
