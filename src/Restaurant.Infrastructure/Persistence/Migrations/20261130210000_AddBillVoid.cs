using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Restaurant.Infrastructure.Persistence;

#nullable disable

namespace Restaurant.Infrastructure.Persistence.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261130210000_AddBillVoid")]
    public partial class AddBillVoid : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "VoidedAtUtc",
                table: "Bills",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "VoidedByUserId",
                table: "Bills",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VoidReason",
                table: "Bills",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Bills_VoidedByUserId",
                table: "Bills",
                column: "VoidedByUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_Bills_Users_VoidedByUserId",
                table: "Bills",
                column: "VoidedByUserId",
                principalTable: "Users",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Bills_Users_VoidedByUserId",
                table: "Bills");

            migrationBuilder.DropIndex(
                name: "IX_Bills_VoidedByUserId",
                table: "Bills");

            migrationBuilder.DropColumn(name: "VoidedAtUtc", table: "Bills");
            migrationBuilder.DropColumn(name: "VoidedByUserId", table: "Bills");
            migrationBuilder.DropColumn(name: "VoidReason", table: "Bills");
        }
    }
}
