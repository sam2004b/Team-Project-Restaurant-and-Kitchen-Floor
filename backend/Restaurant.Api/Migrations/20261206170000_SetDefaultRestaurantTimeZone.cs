using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Restaurant.Api.Data;

namespace Restaurant.Api.Migrations;

[DbContext(typeof(RestaurantDbContext))]
[Migration("20261206170000_SetDefaultRestaurantTimeZone")]
public sealed class SetDefaultRestaurantTimeZone : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Existing restaurants receive Tomsk time. New restaurants inherit the
        // same database default unless an administrator changes it in settings.
        migrationBuilder.Sql("UPDATE restaurants SET \"TimeZoneId\" = 'Asia/Tomsk' WHERE \"TimeZoneId\" IS NULL OR btrim(\"TimeZoneId\") = '';");

        migrationBuilder.AlterColumn<string>(
            name: "TimeZoneId",
            table: "restaurants",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true,
            defaultValue: "Asia/Tomsk",
            oldClrType: typeof(string),
            oldType: "character varying(100)",
            oldMaxLength: 100,
            oldNullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "TimeZoneId",
            table: "restaurants",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true,
            oldClrType: typeof(string),
            oldType: "character varying(100)",
            oldMaxLength: 100,
            oldNullable: true,
            oldDefaultValue: "Asia/Tomsk");
    }
}
