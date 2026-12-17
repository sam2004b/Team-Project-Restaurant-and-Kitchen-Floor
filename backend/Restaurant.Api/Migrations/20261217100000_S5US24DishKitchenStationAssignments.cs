using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Restaurant.Api.Data;

namespace Restaurant.Api.Migrations;

[DbContext(typeof(RestaurantDbContext))]
[Migration("20261217100000_S5US24DishKitchenStationAssignments")]
public sealed class S5US24DishKitchenStationAssignments : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Existing restaurants receive Hot so every existing shared menu dish
        // has a valid restaurant-specific destination after this migration.
        migrationBuilder.Sql("""
            INSERT INTO kitchen_stations ("RestaurantId", "Name", "IsActive")
            SELECT r."Id", 'Hot', TRUE
            FROM restaurants r
            WHERE NOT EXISTS (
                SELECT 1 FROM kitchen_stations s
                WHERE s."RestaurantId" = r."Id"
                  AND s."NormalizedName" = 'HOT');
            """);

        migrationBuilder.CreateTable(
            name: "dish_kitchen_station_assignments",
            columns: table => new
            {
                RestaurantId = table.Column<int>(type: "integer", nullable: false),
                DishId = table.Column<int>(type: "integer", nullable: false),
                KitchenStationId = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_dish_kitchen_station_assignments",
                    x => new { x.RestaurantId, x.DishId });
                table.ForeignKey("FK_dish_kitchen_station_assignments_restaurants_RestaurantId",
                    x => x.RestaurantId, "restaurants", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_dish_kitchen_station_assignments_dishes_DishId",
                    x => x.DishId, "dishes", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_dish_kitchen_station_assignments_kitchen_stations_RestaurantId_KitchenStationId",
                    x => new { x.RestaurantId, x.KitchenStationId }, "kitchen_stations",
                    new[] { "RestaurantId", "Id" }, onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_dish_kitchen_station_assignments_DishId",
            table: "dish_kitchen_station_assignments",
            column: "DishId");

        migrationBuilder.CreateIndex(
            name: "IX_dish_kitchen_station_assignments_RestaurantId_KitchenStationId",
            table: "dish_kitchen_station_assignments",
            columns: new[] { "RestaurantId", "KitchenStationId" });

        migrationBuilder.Sql("""
            INSERT INTO dish_kitchen_station_assignments
                ("RestaurantId", "DishId", "KitchenStationId")
            SELECT r."Id", d."Id", s."Id"
            FROM restaurants r
            CROSS JOIN dishes d
            JOIN kitchen_stations s
              ON s."RestaurantId" = r."Id"
             AND s."NormalizedName" = 'HOT';
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "dish_kitchen_station_assignments");
        // Keep Hot stations: they may have been created by administrators or
        // referenced by later data after deployment.
    }
}
