using BookShoppingCart.Data.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookShoppingCart.Data.Migrations;

/// <summary>
/// Removes cart fields that were no longer read by the application.
/// </summary>
[DbContext(typeof(ApplicationDbContext))]
[Migration("20261202090000_RemoveUnusedCartColumns")]
public partial class RemoveUnusedCartColumns : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "UnitPrice",
            table: "CartDetail");

        migrationBuilder.DropColumn(
            name: "IsDeleted",
            table: "ShoppingCart");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "UnitPrice",
            table: "CartDetail",
            type: "decimal(18,2)",
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<bool>(
            name: "IsDeleted",
            table: "ShoppingCart",
            type: "bit",
            nullable: false,
            defaultValue: false);
    }
}
