using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pnmt.Access.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CreateAccessSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "access");

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:citext", ",,");

            migrationBuilder.CreateTable(
                name: "user_profile",
                schema: "access",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    external_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    email = table.Column<string>(type: "citext", nullable: false),
                    display_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    provider_company = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    account_end_date = table.Column<DateOnly>(type: "date", nullable: true),
                    last_login_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    notification_prefs = table.Column<string>(type: "jsonb", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_profile", x => x.id);
                    table.CheckConstraint("ck_user_profile_status", "status IN ('active', 'suspended', 'disabled')");
                });

            migrationBuilder.CreateTable(
                name: "affiliation",
                schema: "access",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    institution_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: true),
                    revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_affiliation", x => x.id);
                    table.CheckConstraint("ck_affiliation_source", "source IN ('email_domain', 'manual', 'federation')");
                    table.CheckConstraint("ck_affiliation_status", "status IN ('student', 'staff', 'researcher', 'alumni')");
                    table.ForeignKey(
                        name: "fk_affiliation_user",
                        column: x => x.user_id,
                        principalSchema: "access",
                        principalTable: "user_profile",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "affiliation_request",
                schema: "access",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    institution_id = table.Column<Guid>(type: "uuid", nullable: false),
                    affiliation_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    student_number = table.Column<byte[]>(type: "bytea", nullable: true),
                    comment = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    requested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    decided_by = table.Column<Guid>(type: "uuid", nullable: true),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    end_date = table.Column<DateOnly>(type: "date", nullable: true),
                    reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_affiliation_request", x => x.id);
                    table.CheckConstraint("ck_affiliation_request_affiliation_status", "affiliation_status IN ('student', 'staff', 'researcher', 'alumni')");
                    table.CheckConstraint("ck_affiliation_request_status", "status IN ('pending', 'approved', 'rejected')");
                    table.ForeignKey(
                        name: "fk_affiliation_request_user",
                        column: x => x.user_id,
                        principalSchema: "access",
                        principalTable: "user_profile",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "role_assignment",
                schema: "access",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    role = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    scope_unit_id = table.Column<Guid>(type: "uuid", nullable: true),
                    granted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    granted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: true),
                    confirmed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_role_assignment", x => x.id);
                    table.CheckConstraint("ck_role_assignment_national_scope", "scope_unit_id IS NULL OR role <> 'national-admin'");
                    table.CheckConstraint("ck_role_assignment_role", "role IN ('national-admin', 'institution-admin', 'library-manager', 'validator', 'digitization-provider', 'supervisor', 'depositor', 'reader')");
                    table.CheckConstraint("ck_role_assignment_scope", "scope_unit_id IS NOT NULL OR role IN ('national-admin', 'reader', 'depositor', 'supervisor')");
                    table.ForeignKey(
                        name: "fk_role_assignment_user",
                        column: x => x.user_id,
                        principalSchema: "access",
                        principalTable: "user_profile",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_aff_user",
                schema: "access",
                table: "affiliation",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_afr_institution_status",
                schema: "access",
                table: "affiliation_request",
                columns: new[] { "institution_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ux_affiliation_request_pending",
                schema: "access",
                table: "affiliation_request",
                columns: new[] { "user_id", "institution_id" },
                unique: true,
                filter: "status = 'pending'");

            migrationBuilder.CreateIndex(
                name: "ix_ra_scope",
                schema: "access",
                table: "role_assignment",
                column: "scope_unit_id");

            migrationBuilder.CreateIndex(
                name: "ix_ra_user",
                schema: "access",
                table: "role_assignment",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ux_role_assignment_active",
                schema: "access",
                table: "role_assignment",
                columns: new[] { "user_id", "role", "scope_unit_id" },
                unique: true,
                filter: "revoked_at IS NULL")
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ux_user_profile_email",
                schema: "access",
                table: "user_profile",
                column: "email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_user_profile_external_id",
                schema: "access",
                table: "user_profile",
                column: "external_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "affiliation",
                schema: "access");

            migrationBuilder.DropTable(
                name: "affiliation_request",
                schema: "access");

            migrationBuilder.DropTable(
                name: "role_assignment",
                schema: "access");

            migrationBuilder.DropTable(
                name: "user_profile",
                schema: "access");
        }
    }
}
