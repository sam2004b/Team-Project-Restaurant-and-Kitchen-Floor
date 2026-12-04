using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Restaurant.Api.Data;

namespace Restaurant.Api.Migrations;

[DbContext(typeof(RestaurantDbContext))]
[Migration("20261204100000_S4US21DailyReporting")]
public sealed class S4US21DailyReporting : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(name: "TimeZoneId", table: "restaurants",
            type: "character varying(100)", maxLength: 100, nullable: true);
        migrationBuilder.CreateIndex(name: "IX_orders_restaurant_created", table: "orders",
            columns: new[] { "RestaurantId", "CreatedAtUtc" });
        migrationBuilder.CreateIndex(name: "IX_payment_records_restaurant_recorded", table: "payment_records",
            columns: new[] { "RestaurantId", "RecordedAtUtc" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: "IX_payment_records_restaurant_recorded", table: "payment_records");
        migrationBuilder.DropIndex(name: "IX_orders_restaurant_created", table: "orders");
        migrationBuilder.DropColumn(name: "TimeZoneId", table: "restaurants");
    }
}
