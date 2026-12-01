using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Restaurant.Api.Data;

namespace Restaurant.Api.Migrations;

[DbContext(typeof(RestaurantDbContext))]
[Migration("20261201100000_S4US18BillSplits")]
public sealed class S4US18BillSplits : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>("SplitAllocationsJson", "bills", type: "jsonb", nullable: true);
        migrationBuilder.AddColumn<int>("ShareId", "payment_records", type: "integer", nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Refuse to silently erase allocation/payment history.
        migrationBuilder.Sql("""
            DO $$ BEGIN
                IF EXISTS (SELECT 1 FROM bills WHERE "SplitAllocationsJson" IS NOT NULL)
                   OR EXISTS (SELECT 1 FROM payment_records WHERE "ShareId" IS NOT NULL) THEN
                    RAISE EXCEPTION 'Cannot remove bill split history';
                END IF;
            END $$;
            """);
        migrationBuilder.DropColumn("ShareId", "payment_records");
        migrationBuilder.DropColumn("SplitAllocationsJson", "bills");
    }
}
