using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Restaurant.Infrastructure.Persistence;

#nullable disable

namespace Restaurant.Infrastructure.Persistence.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261229210000_UniqueOpenCashierShift")]
    public partial class UniqueOpenCashierShift : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Keep the oldest open shift per cashier. Extra open rows are closed
            // as force-closed using the opening float so the unique index can apply.
            migrationBuilder.Sql(
                """
                WITH ranked AS (
                    SELECT
                        "Id",
                        ROW_NUMBER() OVER (
                            PARTITION BY "TenantId", "CashierUserId"
                            ORDER BY "OpenedAtUtc" ASC, "Id" ASC
                        ) AS rn
                    FROM "CashierShifts"
                    WHERE "Status" = 0
                )
                UPDATE "CashierShifts" s
                SET
                    "Status" = 1,
                    "ClosedAtUtc" = NOW(),
                    "ExpectedCash" = COALESCE(s."ExpectedCash", s."OpeningFloat"),
                    "CountedCash" = COALESCE(s."CountedCash", s."OpeningFloat"),
                    "ClosingNotes" = 'Cierre automático: turno abierto duplicado',
                    "IsForceClosed" = TRUE,
                    "UpdatedAtUtc" = NOW()
                FROM ranked r
                WHERE s."Id" = r."Id" AND r.rn > 1;
                """);

            migrationBuilder.CreateIndex(
                name: "UX_CashierShifts_OpenCashier",
                table: "CashierShifts",
                columns: new[] { "TenantId", "CashierUserId" },
                unique: true,
                filter: "\"Status\" = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_CashierShifts_OpenCashier",
                table: "CashierShifts");
        }
    }
}
