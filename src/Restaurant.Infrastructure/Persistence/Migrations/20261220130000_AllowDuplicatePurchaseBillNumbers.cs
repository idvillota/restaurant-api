using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Restaurant.Infrastructure.Persistence;

#nullable disable

namespace Restaurant.Infrastructure.Persistence.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261220130000_AllowDuplicatePurchaseBillNumbers")]
    public partial class AllowDuplicatePurchaseBillNumbers : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Purchases_TenantId_BillNumber",
                table: "Purchases");

            migrationBuilder.CreateIndex(
                name: "IX_Purchases_TenantId_BillNumber",
                table: "Purchases",
                columns: new[] { "TenantId", "BillNumber" });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Purchases_TenantId_BillNumber",
                table: "Purchases");

            migrationBuilder.CreateIndex(
                name: "IX_Purchases_TenantId_BillNumber",
                table: "Purchases",
                columns: new[] { "TenantId", "BillNumber" },
                unique: true);
        }
    }
}
