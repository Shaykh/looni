using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pnmt.Access.Domain.Roles;
using Pnmt.Access.Domain.Users;
using Pnmt.Infrastructure.Common.Security;

namespace Pnmt.Access.Infrastructure.Configurations;

internal sealed class RoleAssignmentConfiguration : IEntityTypeConfiguration<RoleAssignment>
{
    private static readonly string[] Roles =
    [
        Role.NationalAdmin, Role.InstitutionAdmin, Role.LibraryManager, Role.Validator, Role.DigitizationProvider,
        Role.Supervisor, Role.Depositor, Role.Reader,
    ];

    // Sécurité §3.1 : les seuls rôles qui admettent une portée nulle.
    private static readonly string[] Unscoped = [Role.NationalAdmin, Role.Reader, Role.Depositor, Role.Supervisor];

    public void Configure(EntityTypeBuilder<RoleAssignment> builder)
    {
        builder.ToTable("role_assignment", table =>
        {
            table.HasCheckConstraint("ck_role_assignment_role", Codes.In("role", Roles));
            table.HasCheckConstraint(
                "ck_role_assignment_scope", $"scope_unit_id IS NOT NULL OR {Codes.In("role", Unscoped)}");
            // Le rôle national est global : une portée serait ignorée, et se lirait à tort comme une restriction.
            table.HasCheckConstraint(
                "ck_role_assignment_national_scope", $"scope_unit_id IS NULL OR role <> '{Role.NationalAdmin}'");
            // Sécurité §2 : reader n'a pas de portée ; elle rattacherait le compte à un établissement.
            table.HasCheckConstraint(
                "ck_role_assignment_reader_scope", $"scope_unit_id IS NULL OR role <> '{Role.Reader}'");
        });
        builder.HasKey(a => a.Id).HasName("pk_role_assignment");
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Role).HasMaxLength(RoleAssignment.RoleMaxLength);
        builder.HasOne<UserProfile>().WithMany().HasForeignKey(a => a.UserId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_role_assignment_user");
        builder.HasIndex(a => a.UserId).HasDatabaseName("ix_ra_user");
        builder.HasIndex(a => a.ScopeUnitId).HasDatabaseName("ix_ra_scope");

        // Deux portées nulles sont identiques : sans cela, un rôle national pourrait être attribué deux fois.
        builder.HasIndex(a => new { a.UserId, a.Role, a.ScopeUnitId })
            .IsUnique()
            .AreNullsDistinct(false)
            .HasFilter("revoked_at IS NULL")
            .HasDatabaseName(AccessConstraints.ActiveRoleAssignment);
    }
}
