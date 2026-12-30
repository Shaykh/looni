using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pnmt.Access.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddNationalEndDateCeiling : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "national_end_date_ceiling",
                schema: "access",
                table: "user_profile",
                type: "date",
                nullable: true);

            // Origine inconnue des dates déjà posées : elles sont traitées comme nationales, donc plafonds (RG-018).
            migrationBuilder.Sql(
                "UPDATE access.user_profile SET national_end_date_ceiling = account_end_date WHERE account_end_date IS NOT NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "national_end_date_ceiling",
                schema: "access",
                table: "user_profile");
        }
    }
}
