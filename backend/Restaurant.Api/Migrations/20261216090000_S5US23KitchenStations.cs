using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using Restaurant.Api.Data;

namespace Restaurant.Api.Migrations;

[DbContext(typeof(RestaurantDbContext))]
[Migration("20261216090000_S5US23KitchenStations")]
public sealed class S5US23KitchenStations : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "kitchen_stations",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                RestaurantId = table.Column<int>(type: "integer", nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                NormalizedName = table.Column<string>(type: "character varying(100)", maxLength: 100,
                    nullable: false, computedColumnSql: "upper(btrim(\"Name\"))", stored: true),
                IsActive = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_kitchen_stations", x => x.Id);
                table.UniqueConstraint("AK_kitchen_stations_RestaurantId_Id", x => new { x.RestaurantId, x.Id });
                table.CheckConstraint("CK_kitchen_stations_name_not_blank", "length(btrim(\"Name\")) > 0");
                table.ForeignKey("FK_kitchen_stations_restaurants_RestaurantId",
                    x => x.RestaurantId, "restaurants", "Id", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "UX_kitchen_stations_restaurant_name",
            table: "kitchen_stations",
            columns: new[] { "RestaurantId", "NormalizedName" },
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropTable("kitchen_stations");
}
