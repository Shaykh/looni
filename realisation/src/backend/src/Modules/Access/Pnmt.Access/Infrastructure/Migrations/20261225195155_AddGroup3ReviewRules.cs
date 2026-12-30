using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pnmt.Access.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddGroup3ReviewRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "mfa_login_at",
                schema: "access",
                table: "user_profile",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "status_liftable_by_institution",
                schema: "access",
                table: "user_profile",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "end_date_brought_forward",
                schema: "access",
                table: "affiliation",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "pending_activation",
                schema: "access",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pending_activation", x => x.user_id);
                    table.ForeignKey(
                        name: "fk_pending_activation_user",
                        column: x => x.user_id,
                        principalSchema: "access",
                        principalTable: "user_profile",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_role_assignment_reader_scope",
                schema: "access",
                table: "role_assignment",
                sql: "scope_unit_id IS NULL OR role <> 'reader'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "pending_activation",
                schema: "access");

            migrationBuilder.DropCheckConstraint(
                name: "ck_role_assignment_reader_scope",
                schema: "access",
                table: "role_assignment");

            migrationBuilder.DropColumn(
                name: "mfa_login_at",
                schema: "access",
                table: "user_profile");

            migrationBuilder.DropColumn(
                name: "status_liftable_by_institution",
                schema: "access",
                table: "user_profile");

            migrationBuilder.DropColumn(
                name: "end_date_brought_forward",
                schema: "access",
                table: "affiliation");
        }
    }
}
