using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pnmt.IntegrationTests.Platform.Migrations
{
    /// <inheritdoc />
    public partial class CreateLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "testledger");

            migrationBuilder.CreateTable(
                name: "ledger_entry",
                schema: "testledger",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "text", nullable: false),
                    owner_label = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ledger_entry", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ux_ledger_entry_code",
                schema: "testledger",
                table: "ledger_entry",
                column: "code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ledger_entry",
                schema: "testledger");
        }
    }
}
