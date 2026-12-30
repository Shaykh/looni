using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pnmt.Access.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddProviderEndedOn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "provider_ended_on",
                schema: "access",
                table: "user_profile",
                type: "date",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "provider_ended_on",
                schema: "access",
                table: "user_profile");
        }
    }
}
