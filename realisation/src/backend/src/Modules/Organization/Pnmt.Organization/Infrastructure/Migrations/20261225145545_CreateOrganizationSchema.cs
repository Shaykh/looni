using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pnmt.Organization.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CreateOrganizationSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "organization");

            migrationBuilder.CreateTable(
                name: "discipline",
                schema: "organization",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    parent_id = table.Column<Guid>(type: "uuid", nullable: true),
                    code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_discipline", x => x.id);
                    table.ForeignKey(
                        name: "fk_discipline_parent",
                        column: x => x.parent_id,
                        principalSchema: "organization",
                        principalTable: "discipline",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "unit",
                schema: "organization",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    parent_id = table.Column<Guid>(type: "uuid", nullable: true),
                    institution_id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    acronym = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    sector = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    website = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                    active = table.Column<bool>(type: "boolean", nullable: false),
                    valid_from = table.Column<DateOnly>(type: "date", nullable: false),
                    valid_to = table.Column<DateOnly>(type: "date", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_unit", x => x.id);
                    table.ForeignKey(
                        name: "fk_unit_parent",
                        column: x => x.parent_id,
                        principalSchema: "organization",
                        principalTable: "unit",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "institution_settings",
                schema: "organization",
                columns: table => new
                {
                    institution_id = table.Column<Guid>(type: "uuid", nullable: false),
                    validation_levels = table.Column<string>(type: "jsonb", nullable: false),
                    default_access_policy = table.Column<string>(type: "jsonb", nullable: false),
                    additional_required_fields = table.Column<string[]>(type: "text[]", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_institution_settings", x => x.institution_id);
                    table.ForeignKey(
                        name: "fk_institution_settings_institution",
                        column: x => x.institution_id,
                        principalSchema: "organization",
                        principalTable: "unit",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "unit_closure",
                schema: "organization",
                columns: table => new
                {
                    ancestor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    descendant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    depth = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_unit_closure", x => new { x.ancestor_id, x.descendant_id });
                    table.ForeignKey(
                        name: "fk_unit_closure_ancestor",
                        column: x => x.ancestor_id,
                        principalSchema: "organization",
                        principalTable: "unit",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_unit_closure_descendant",
                        column: x => x.descendant_id,
                        principalSchema: "organization",
                        principalTable: "unit",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "unit_history",
                schema: "organization",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    unit_id = table.Column<Guid>(type: "uuid", nullable: false),
                    changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    changed_by = table.Column<Guid>(type: "uuid", nullable: true),
                    change = table.Column<string>(type: "jsonb", nullable: false),
                    reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_unit_history", x => x.id);
                    table.ForeignKey(
                        name: "fk_unit_history_unit",
                        column: x => x.unit_id,
                        principalSchema: "organization",
                        principalTable: "unit",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "institution_email_domain",
                schema: "organization",
                columns: table => new
                {
                    domain = table.Column<string>(type: "character varying(253)", maxLength: 253, nullable: false),
                    institution_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_institution_email_domain", x => x.domain);
                    table.ForeignKey(
                        name: "fk_institution_email_domain_settings",
                        column: x => x.institution_id,
                        principalSchema: "organization",
                        principalTable: "institution_settings",
                        principalColumn: "institution_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_discipline_parent",
                schema: "organization",
                table: "discipline",
                column: "parent_id");

            migrationBuilder.CreateIndex(
                name: "ix_institution_email_domain_institution",
                schema: "organization",
                table: "institution_email_domain",
                column: "institution_id");

            migrationBuilder.CreateIndex(
                name: "ix_unit_institution",
                schema: "organization",
                table: "unit",
                column: "institution_id");

            migrationBuilder.CreateIndex(
                name: "ix_unit_parent",
                schema: "organization",
                table: "unit",
                column: "parent_id");

            migrationBuilder.CreateIndex(
                name: "ix_closure_descendant",
                schema: "organization",
                table: "unit_closure",
                column: "descendant_id");

            migrationBuilder.CreateIndex(
                name: "ix_history_unit",
                schema: "organization",
                table: "unit_history",
                column: "unit_id");

            // Unicité sans tenir compte de la casse, parmi les unités actives seulement (RG-001, H3, DAT §8.1) :
            // index sur expression, hors du modèle EF. Noms repris par OrganizationConstraints.
            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX ux_unit_institution_name
                    ON organization.unit (lower(name)) WHERE parent_id IS NULL AND active;
                CREATE UNIQUE INDEX ux_unit_institution_acronym
                    ON organization.unit (lower(acronym)) WHERE parent_id IS NULL AND active;
                CREATE UNIQUE INDEX ux_unit_parent_name
                    ON organization.unit (parent_id, lower(name)) WHERE parent_id IS NOT NULL AND active;
                CREATE UNIQUE INDEX ux_discipline_code ON organization.discipline (lower(code));
                """);

            // Seule lecture inter-schémas autorisée (DAT §12) ; chaque unité y est son propre descendant.
            migrationBuilder.Sql("""
                CREATE VIEW organization.v_unit_descendants AS
                    SELECT ancestor_id, descendant_id FROM organization.unit_closure;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Les index sur expression disparaissent avec leurs tables ; la vue doit être supprimée avant.
            migrationBuilder.Sql("DROP VIEW organization.v_unit_descendants;");

            migrationBuilder.DropTable(
                name: "discipline",
                schema: "organization");

            migrationBuilder.DropTable(
                name: "institution_email_domain",
                schema: "organization");

            migrationBuilder.DropTable(
                name: "unit_closure",
                schema: "organization");

            migrationBuilder.DropTable(
                name: "unit_history",
                schema: "organization");

            migrationBuilder.DropTable(
                name: "institution_settings",
                schema: "organization");

            migrationBuilder.DropTable(
                name: "unit",
                schema: "organization");
        }
    }
}
