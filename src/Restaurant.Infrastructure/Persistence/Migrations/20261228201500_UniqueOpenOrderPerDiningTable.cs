using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Restaurant.Infrastructure.Persistence;

#nullable disable

namespace Restaurant.Infrastructure.Persistence.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261228201500_UniqueOpenOrderPerDiningTable")]
    public partial class UniqueOpenOrderPerDiningTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Repair any table that currently has more than one Draft/Open order,
            // including tenant bc6dd589-2c6d-4d89-b89b-16ae6d97eab1 if the race
            // happens again before this migration is applied.
            migrationBuilder.Sql(
                """
                CREATE TEMP TABLE tmp_dup_open_orders AS
                WITH open_orders AS (
                    SELECT
                        o."Id",
                        o."TenantId",
                        o."DiningTableId",
                        o."OpenedAtUtc",
                        o."Total",
                        COALESCE((
                            SELECT COUNT(*)
                            FROM "SalesOrderLines" l
                            WHERE l."SalesOrderId" = o."Id" AND l."Quantity" > 0
                        ), 0) AS active_lines
                    FROM "SalesOrders" o
                    WHERE o."DiningTableId" IS NOT NULL
                      AND o."Status" IN (0, 1)
                ),
                ranked AS (
                    SELECT
                        open_orders.*,
                        ROW_NUMBER() OVER (
                            PARTITION BY "TenantId", "DiningTableId"
                            ORDER BY active_lines DESC, "Total" DESC, "OpenedAtUtc" ASC, "Id" ASC
                        ) AS rn,
                        FIRST_VALUE("Id") OVER (
                            PARTITION BY "TenantId", "DiningTableId"
                            ORDER BY active_lines DESC, "Total" DESC, "OpenedAtUtc" ASC, "Id" ASC
                        ) AS keeper_id
                    FROM open_orders
                )
                SELECT "Id" AS extra_id, keeper_id, "TenantId", "DiningTableId"
                FROM ranked
                WHERE rn > 1;

                DO $$
                BEGIN
                    IF EXISTS (
                        SELECT 1
                        FROM tmp_dup_open_orders d
                        JOIN "BillSalesOrders" b ON b."SalesOrderId" = d.extra_id
                    ) OR EXISTS (
                        SELECT 1
                        FROM tmp_dup_open_orders d
                        JOIN "Invoices" i ON i."SalesOrderId" = d.extra_id
                    ) OR EXISTS (
                        SELECT 1
                        FROM tmp_dup_open_orders d
                        JOIN "Payments" p ON p."SalesOrderId" = d.extra_id
                    ) THEN
                        RAISE EXCEPTION
                            'Cannot repair duplicate open table orders because a duplicate is linked to a bill, invoice, or payment.';
                    END IF;
                END $$;

                UPDATE "SalesOrderLines" l
                SET "SalesOrderId" = d.keeper_id
                FROM tmp_dup_open_orders d
                WHERE l."SalesOrderId" = d.extra_id;

                UPDATE "SalesOrders" o
                SET
                    "Subtotal" = COALESCE((
                        SELECT SUM(l."LineTotal")
                        FROM "SalesOrderLines" l
                        WHERE l."SalesOrderId" = o."Id" AND l."Quantity" > 0
                    ), 0),
                    "TaxAmount" = 0,
                    "Total" = COALESCE((
                        SELECT SUM(l."LineTotal")
                        FROM "SalesOrderLines" l
                        WHERE l."SalesOrderId" = o."Id" AND l."Quantity" > 0
                    ), 0),
                    "Status" = CASE
                        WHEN o."Status" = 0 AND EXISTS (
                            SELECT 1
                            FROM "SalesOrderLines" l
                            WHERE l."SalesOrderId" = o."Id"
                              AND l."SentToKitchenAtUtc" IS NOT NULL
                              AND l."Quantity" > 0
                        ) THEN 1
                        ELSE o."Status"
                    END,
                    "UpdatedAtUtc" = NOW()
                WHERE o."Id" IN (SELECT DISTINCT keeper_id FROM tmp_dup_open_orders);

                UPDATE "SalesOrders" o
                SET
                    "Status" = 3,
                    "ClosedAtUtc" = NOW(),
                    "VoidReason" = 'Pedido duplicado en la misma mesa',
                    "Subtotal" = 0,
                    "TaxAmount" = 0,
                    "Total" = 0,
                    "UpdatedAtUtc" = NOW()
                FROM tmp_dup_open_orders d
                WHERE o."Id" = d.extra_id;

                DROP TABLE tmp_dup_open_orders;
                """);

            migrationBuilder.CreateIndex(
                name: "UX_SalesOrders_OpenDiningTable",
                table: "SalesOrders",
                columns: new[] { "TenantId", "DiningTableId" },
                unique: true,
                filter: "\"DiningTableId\" IS NOT NULL AND \"Status\" IN (0, 1)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_SalesOrders_OpenDiningTable",
                table: "SalesOrders");
        }
    }
}
