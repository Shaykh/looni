using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pnmt.Access.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddExpiryTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly[]>(
                name: "expiry_notice_end_dates",
                schema: "access",
                table: "affiliation",
                type: "date[]",
                nullable: false,
                defaultValue: new DateOnly[0]);

            migrationBuilder.AddColumn<DateOnly>(
                name: "expiry_published_for",
                schema: "access",
                table: "affiliation",
                type: "date",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "account_expiry_mark",
                schema: "access",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_account_expiry_mark", x => new { x.user_id, x.kind, x.end_date });
                    table.ForeignKey(
                        name: "fk_account_expiry_mark_user",
                        column: x => x.user_id,
                        principalSchema: "access",
                        principalTable: "user_profile",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "scheduled_job",
                schema: "access",
                columns: table => new
                {
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    last_run_on = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_scheduled_job", x => x.name);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "account_expiry_mark",
                schema: "access");

            migrationBuilder.DropTable(
                name: "scheduled_job",
                schema: "access");

            migrationBuilder.DropColumn(
                name: "expiry_notice_end_dates",
                schema: "access",
                table: "affiliation");

            migrationBuilder.DropColumn(
                name: "expiry_published_for",
                schema: "access",
                table: "affiliation");
        }
    }
}
