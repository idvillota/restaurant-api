using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Restaurant.Infrastructure.Persistence;

#nullable disable

namespace Restaurant.Infrastructure.Persistence.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261214180000_AddIngredientStockIntakeAndProduction")]
    public partial class AddIngredientStockIntakeAndProduction : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "StockIntake",
                table: "Ingredients",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "IngredientProductionDocuments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentNumber = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IngredientProductionDocuments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IngredientProductionDocuments_Users_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "IngredientProductionLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    IngredientProductionDocumentId = table.Column<Guid>(type: "uuid", nullable: false),
                    IngredientId = table.Column<Guid>(type: "uuid", nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    StockQuantitySnapshot = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IngredientProductionLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IngredientProductionLines_IngredientProductionDocuments_IngredientProductionDocumentId",
                        column: x => x.IngredientProductionDocumentId,
                        principalTable: "IngredientProductionDocuments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_IngredientProductionLines_Ingredients_IngredientId",
                        column: x => x.IngredientId,
                        principalTable: "Ingredients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_IngredientProductionDocuments_CreatedByUserId",
                table: "IngredientProductionDocuments",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_IngredientProductionDocuments_TenantId_DocumentNumber",
                table: "IngredientProductionDocuments",
                columns: new[] { "TenantId", "DocumentNumber" });

            migrationBuilder.CreateIndex(
                name: "IX_IngredientProductionDocuments_TenantId_OccurredAtUtc",
                table: "IngredientProductionDocuments",
                columns: new[] { "TenantId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_IngredientProductionLines_IngredientId",
                table: "IngredientProductionLines",
                column: "IngredientId");

            migrationBuilder.CreateIndex(
                name: "IX_IngredientProductionLines_IngredientProductionDocumentId_IngredientId",
                table: "IngredientProductionLines",
                columns: new[] { "IngredientProductionDocumentId", "IngredientId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IngredientProductionLines_TenantId_IngredientId",
                table: "IngredientProductionLines",
                columns: new[] { "TenantId", "IngredientId" });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "IngredientProductionLines");
            migrationBuilder.DropTable(name: "IngredientProductionDocuments");
            migrationBuilder.DropColumn(name: "StockIntake", table: "Ingredients");
        }
    }
}
