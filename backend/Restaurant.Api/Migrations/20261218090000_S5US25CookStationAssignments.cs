using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Restaurant.Api.Data;

namespace Restaurant.Api.Migrations;

[DbContext(typeof(RestaurantDbContext))]
[Migration("20261218090000_S5US25CookStationAssignments")]
public sealed class S5US25CookStationAssignments : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "cook_station_assignments",
            columns: table => new
            {
                RestaurantId = table.Column<int>(type: "integer", nullable: false),
                StaffMembershipId = table.Column<int>(type: "integer", nullable: false),
                KitchenStationId = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_cook_station_assignments",
                    x => new { x.RestaurantId, x.StaffMembershipId });
                table.ForeignKey("FK_cook_station_membership",
                    x => new { x.RestaurantId, x.StaffMembershipId }, "staff_memberships",
                    new[] { "RestaurantId", "Id" }, onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_cook_station_station",
                    x => new { x.RestaurantId, x.KitchenStationId }, "kitchen_stations",
                    new[] { "RestaurantId", "Id" }, onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex(
            name: "IX_cook_station_assignments_RestaurantId_KitchenStationId",
            table: "cook_station_assignments",
            columns: new[] { "RestaurantId", "KitchenStationId" });
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropTable("cook_station_assignments");
}
