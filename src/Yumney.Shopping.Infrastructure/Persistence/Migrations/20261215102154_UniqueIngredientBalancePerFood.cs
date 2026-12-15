using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261215102154_UniqueIngredientBalancePerFood : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Concurrent projections could create two rows for the same owner,
        // food and unit; fold them into the oldest row so the unique index
        // can be created.
        migrationBuilder.Sql(
            """
            WITH ranked AS (
                SELECT "Id",
                       FIRST_VALUE("Id") OVER (PARTITION BY "OwnerId", "NameKey", COALESCE("Unit", '') ORDER BY "Id") AS "KeepId"
                FROM "IngredientBalanceReadItems"
            ),
            totals AS (
                SELECT ranked."KeepId",
                       SUM(item."BoughtTotal") AS "BoughtTotal",
                       SUM(item."ConsumedTotal") AS "ConsumedTotal",
                       SUM(item."RemovedTotal") AS "RemovedTotal",
                       MAX(item."LastBoughtAt") AS "LastBoughtAt",
                       MAX(item."LastUpdated") AS "LastUpdated"
                FROM "IngredientBalanceReadItems" item
                JOIN ranked ON ranked."Id" = item."Id"
                GROUP BY ranked."KeepId"
                HAVING COUNT(*) > 1
            )
            UPDATE "IngredientBalanceReadItems" keep
            SET "BoughtTotal" = totals."BoughtTotal",
                "ConsumedTotal" = totals."ConsumedTotal",
                "RemovedTotal" = totals."RemovedTotal",
                "LastBoughtAt" = totals."LastBoughtAt",
                "LastUpdated" = totals."LastUpdated"
            FROM totals
            WHERE keep."Id" = totals."KeepId";

            DELETE FROM "IngredientBalanceReadItems" item
            USING (
                SELECT "Id",
                       FIRST_VALUE("Id") OVER (PARTITION BY "OwnerId", "NameKey", COALESCE("Unit", '') ORDER BY "Id") AS "KeepId"
                FROM "IngredientBalanceReadItems"
            ) ranked
            WHERE item."Id" = ranked."Id" AND ranked."Id" <> ranked."KeepId";
            """);

        migrationBuilder.DropIndex(
            name: "IX_IngredientBalanceReadItems_OwnerId_NameKey_Unit",
            table: "IngredientBalanceReadItems");

        migrationBuilder.CreateIndex(
            name: "IX_IngredientBalanceReadItems_OwnerId_NameKey_Unit",
            table: "IngredientBalanceReadItems",
            columns: new[] { "OwnerId", "NameKey", "Unit" },
            unique: true)
            .Annotation("Npgsql:NullsDistinct", false);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_IngredientBalanceReadItems_OwnerId_NameKey_Unit",
            table: "IngredientBalanceReadItems");

        migrationBuilder.CreateIndex(
            name: "IX_IngredientBalanceReadItems_OwnerId_NameKey_Unit",
            table: "IngredientBalanceReadItems",
            columns: new[] { "OwnerId", "NameKey", "Unit" });
    }
}
