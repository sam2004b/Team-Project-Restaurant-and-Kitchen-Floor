using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Restaurant.Api.Data;

#nullable disable

namespace Restaurant.Api.Migrations;

[DbContext(typeof(RestaurantDbContext))]
[Migration("20261222100000_S5US28DishLunchPricing")]
public partial class S5US28DishLunchPricing : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "LunchPrice", table: "dishes",
            type: "numeric(10,2)", precision: 10, scale: 2, nullable: true);
        migrationBuilder.AddColumn<TimeOnly?>(
            name: "LunchStartTime", table: "dishes",
            type: "time without time zone", nullable: true);
        migrationBuilder.AddColumn<TimeOnly?>(
            name: "LunchEndTime", table: "dishes",
            type: "time without time zone", nullable: true);
        migrationBuilder.AddColumn<int[]>(
            name: "LunchDays", table: "dishes",
            type: "integer[]", nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "CK_dishes_lunch_price_positive", table: "dishes",
            sql: "\"LunchPrice\" IS NULL OR \"LunchPrice\" > 0");
        migrationBuilder.AddCheckConstraint(
            name: "CK_dishes_lunch_rule_consistent", table: "dishes",
            sql: "(\"LunchPrice\" IS NULL AND \"LunchStartTime\" IS NULL " +
                 "AND \"LunchEndTime\" IS NULL AND \"LunchDays\" IS NULL) OR " +
                 "(\"LunchPrice\" IS NOT NULL AND \"LunchStartTime\" IS NOT NULL " +
                 "AND \"LunchEndTime\" IS NOT NULL AND \"LunchDays\" IS NOT NULL " +
                 "AND \"LunchEndTime\" > \"LunchStartTime\" " +
                 "AND cardinality(\"LunchDays\") BETWEEN 1 AND 7 " +
                 "AND \"LunchDays\" <@ ARRAY[1,2,3,4,5,6,7])");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint("CK_dishes_lunch_rule_consistent", "dishes");
        migrationBuilder.DropCheckConstraint("CK_dishes_lunch_price_positive", "dishes");
        migrationBuilder.DropColumn("LunchPrice", "dishes");
        migrationBuilder.DropColumn("LunchStartTime", "dishes");
        migrationBuilder.DropColumn("LunchEndTime", "dishes");
        migrationBuilder.DropColumn("LunchDays", "dishes");
    }
}
