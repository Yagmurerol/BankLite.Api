using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BankLite.Api.Migrations
{
    // Bu geçiş eskiden TwoFactorChallenges tablosunu ikinci kez siliyor, TermDeposits ve Alerts'i de
    // yeniden oluşturuyordu; bu yüzden boş bir veritabanında kurulum yarıda kalıyordu. Önceki geçişler
    // o yapıyı zaten kuruyor, burada yalnızca gerçek farklar kaldı.
    /// <inheritdoc />
    public partial class AddTransferIdempotency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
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

            migrationBuilder.AlterColumn<decimal>(
                name: "Rate",
                table: "TermDeposits",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,2)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<decimal>(
                name: "Rate",
                table: "TermDeposits",
                type: "decimal(18,2)",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(5,2)",
                oldPrecision: 5,
                oldScale: 2);

            migrationBuilder.DropColumn(
                name: "IdempotencyKey",
                table: "Transfers");

            migrationBuilder.DropColumn(
                name: "RequestHash",
                table: "Transfers");
        }
    }
}
