using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Restaurant.Infrastructure.Persistence;

#nullable disable

namespace Restaurant.Infrastructure.Persistence.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261226140000_AddCashierShiftForceCloseAudit")]
    public partial class AddCashierShiftForceCloseAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ClosedByUserId",
                table: "CashierShifts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsForceClosed",
                table: "CashierShifts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_CashierShifts_ClosedByUserId",
                table: "CashierShifts",
                column: "ClosedByUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_CashierShifts_Users_ClosedByUserId",
                table: "CashierShifts",
                column: "ClosedByUserId",
                principalTable: "Users",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CashierShifts_Users_ClosedByUserId",
                table: "CashierShifts");

            migrationBuilder.DropIndex(
                name: "IX_CashierShifts_ClosedByUserId",
                table: "CashierShifts");

            migrationBuilder.DropColumn(
                name: "ClosedByUserId",
                table: "CashierShifts");

            migrationBuilder.DropColumn(
                name: "IsForceClosed",
                table: "CashierShifts");
        }
    }
}
