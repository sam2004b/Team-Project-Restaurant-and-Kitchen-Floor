using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using Restaurant.Api.Data;

namespace Restaurant.Api.Migrations;

[DbContext(typeof(RestaurantDbContext))]
[Migration("20261203100000_S4US20Reservations")]
public sealed class S4US20Reservations : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "reservations",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                RestaurantId = table.Column<int>(type: "integer", nullable: false),
                DiningTableId = table.Column<int>(type: "integer", nullable: false),
                StartsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                EndsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                PartySize = table.Column<int>(type: "integer", nullable: false),
                Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_reservations", r => r.Id);
                table.ForeignKey("FK_reservations_dining_tables_RestaurantId_DiningTableId",
                    r => new { r.RestaurantId, r.DiningTableId }, "dining_tables",
                    principalColumns: new[] { "RestaurantId", "Id" }, onDelete: ReferentialAction.Restrict);
                table.CheckConstraint("CK_reservations_period", "\"EndsAtUtc\" > \"StartsAtUtc\"");
                table.CheckConstraint("CK_reservations_party_size", "\"PartySize\" > 0");
                table.CheckConstraint("CK_reservations_status", "\"Status\" IN ('Confirmed', 'Cancelled', 'Completed')");
            });
        migrationBuilder.CreateIndex("IX_reservations_RestaurantId_DiningTableId_StartsAtUtc",
            "reservations", new[] { "RestaurantId", "DiningTableId", "StartsAtUtc" });
        // EF Core 8 has no exclusion-constraint mapping. Keep this in migration SQL.
        migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS btree_gist;");
        migrationBuilder.Sql("""
            ALTER TABLE reservations ADD CONSTRAINT "EX_reservations_no_overlap"
            EXCLUDE USING gist (
                "RestaurantId" WITH =,
                "DiningTableId" WITH =,
                tstzrange("StartsAtUtc", "EndsAtUtc", '[)') WITH &&
            ) WHERE ("Status" = 'Confirmed');
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("reservations");
        // Do not remove a shared PostgreSQL extension.
    }
}
