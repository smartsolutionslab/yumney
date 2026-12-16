using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261215093835_AddFoodAliases : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "FoodAliases",
            columns: table => new
            {
                Alias = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                FoodKey = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                GermanName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                EnglishName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Category = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                LearnedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FoodAliases", x => x.Alias);
            });

        migrationBuilder.CreateIndex(
            name: "IX_FoodAliases_FoodKey",
            table: "FoodAliases",
            column: "FoodKey");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "FoodAliases");
    }
}
