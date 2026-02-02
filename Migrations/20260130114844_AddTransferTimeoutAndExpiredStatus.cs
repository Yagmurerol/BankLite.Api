using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BankLite.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddTransferTimeoutAndExpiredStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "PendingExpiresAt",
                table: "Transfers",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PendingExpiresAt",
                table: "Transfers");
        }
    }
}
