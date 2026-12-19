using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Restaurant.Api.Data;

#nullable disable

namespace Restaurant.Api.Migrations;

[DbContext(typeof(RestaurantDbContext))]
[Migration("20261219120000_S5US26OrderReadinessNotifications")]
public partial class S5US26OrderReadinessNotifications : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Collapse historical per-dish entries to one entry per order/waiter.
        migrationBuilder.Sql("""
            DELETE FROM waiter_notifications a
            USING waiter_notifications b
            WHERE a."OrderId" = b."OrderId"
              AND a."WaiterStaffMembershipId" = b."WaiterStaffMembershipId"
              AND a."Id" > b."Id";
            """);

        migrationBuilder.DropIndex(
            name: "UX_waiter_notifications_item_waiter",
            table: "waiter_notifications");

        migrationBuilder.AlterColumn<int>(
            name: "OrderItemId",
            table: "waiter_notifications",
            type: "integer",
            nullable: true,
            oldClrType: typeof(int),
            oldType: "integer");

        migrationBuilder.CreateIndex(
            name: "UX_waiter_notifications_order_waiter",
            table: "waiter_notifications",
            columns: new[] { "OrderId", "WaiterStaffMembershipId" },
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "UX_waiter_notifications_order_waiter",
            table: "waiter_notifications");

        migrationBuilder.AlterColumn<int>(
            name: "OrderItemId",
            table: "waiter_notifications",
            type: "integer",
            nullable: false,
            defaultValue: 0,
            oldClrType: typeof(int),
            oldType: "integer",
            oldNullable: true);

        migrationBuilder.CreateIndex(
            name: "UX_waiter_notifications_item_waiter",
            table: "waiter_notifications",
            columns: new[] { "OrderItemId", "WaiterStaffMembershipId" },
            unique: true);
    }
}
