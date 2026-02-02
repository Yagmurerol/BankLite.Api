using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BankLite.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddTransferIdempotency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TwoFactorChallenges");

            migrationBuilder.DropColumn(
                name: "Amount",
                table: "TermDeposits");

            migrationBuilder.DropColumn(
                name: "InterestRate",
                table: "TermDeposits");

            migrationBuilder.RenameColumn(
                name: "OpenedAt",
                table: "TermDeposits",
                newName: "StartDate");

            migrationBuilder.RenameColumn(
                name: "DaysToMaturity",
                table: "TermDeposits",
                newName: "Status");

            migrationBuilder.AddColumn<string>(
                name: "IdempotencyKey",
                table: "Transfers",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RequestHash",
                table: "Transfers",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ClosedAt",
                table: "TermDeposits",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FromAccountId",
                table: "TermDeposits",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "PayoutAccountId",
                table: "TermDeposits",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "PayoutAmount",
                table: "TermDeposits",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Principal",
                table: "TermDeposits",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "Rate",
                table: "TermDeposits",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "Alerts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Message = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IsRead = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Alerts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Alerts_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Alerts_UserId",
                table: "Alerts",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Alerts");

            migrationBuilder.DropColumn(
                name: "IdempotencyKey",
                table: "Transfers");

            migrationBuilder.DropColumn(
                name: "RequestHash",
                table: "Transfers");

            migrationBuilder.DropColumn(
                name: "ClosedAt",
                table: "TermDeposits");

            migrationBuilder.DropColumn(
                name: "FromAccountId",
                table: "TermDeposits");

            migrationBuilder.DropColumn(
                name: "PayoutAccountId",
                table: "TermDeposits");

            migrationBuilder.DropColumn(
                name: "PayoutAmount",
                table: "TermDeposits");

            migrationBuilder.DropColumn(
                name: "Principal",
                table: "TermDeposits");

            migrationBuilder.DropColumn(
                name: "Rate",
                table: "TermDeposits");

            migrationBuilder.RenameColumn(
                name: "Status",
                table: "TermDeposits",
                newName: "DaysToMaturity");

            migrationBuilder.RenameColumn(
                name: "StartDate",
                table: "TermDeposits",
                newName: "OpenedAt");

            migrationBuilder.AddColumn<decimal>(
                name: "Amount",
                table: "TermDeposits",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "InterestRate",
                table: "TermDeposits",
                type: "decimal(5,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "TwoFactorChallenges",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TwoFactorChallenges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TwoFactorChallenges_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TwoFactorChallenges_UserId",
                table: "TwoFactorChallenges",
                column: "UserId");
        }
    }
}
