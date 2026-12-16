using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Restaurant.Infrastructure.Persistence;

#nullable disable

namespace Restaurant.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Partial unique index: one Draft/Open SalesOrder per (TenantId, DiningTableId).
    /// Run DEV/staging cleanup SQL before applying this migration in each environment.
    /// </summary>
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261216033000_AddUniqueActiveSalesOrderPerTable")]
    public partial class AddUniqueActiveSalesOrderPerTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "UX_SalesOrders_OneOpenPerTable",
                table: "SalesOrders",
                columns: new[] { "TenantId", "DiningTableId" },
                unique: true,
                filter: "\"DiningTableId\" IS NOT NULL AND \"Status\" IN (0, 1)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_SalesOrders_OneOpenPerTable",
                table: "SalesOrders");
        }
    }
}
