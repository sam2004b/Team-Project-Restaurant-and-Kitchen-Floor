using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Restaurant.Api.Data;

namespace Restaurant.Api.Migrations;

[DbContext(typeof(RestaurantDbContext))]
[Migration("20261202130000_S4US19TakeawayOrders")]
public sealed class S4US19TakeawayOrders : Migration
{
    private static readonly string[] Dependents = { "bills", "order_change_audits", "order_history_events", "waiter_notifications" };
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        foreach (var table in Dependents)
        {
            migrationBuilder.Sql($"ALTER TABLE {table} DROP CONSTRAINT \"FK_{table}_orders_RestaurantId_DiningTableId_OrderId\";");
            migrationBuilder.Sql($"ALTER TABLE {table} ALTER COLUMN \"DiningTableId\" DROP NOT NULL;");
            migrationBuilder.Sql($"ALTER TABLE {table} ADD CONSTRAINT \"FK_{table}_orders_RestaurantId_OrderId\" FOREIGN KEY (\"RestaurantId\", \"OrderId\") REFERENCES orders (\"RestaurantId\", \"Id\") ON DELETE RESTRICT;");
            migrationBuilder.Sql($"DROP INDEX IF EXISTS \"IX_{table}_RestaurantId_DiningTableId_OrderId\";");
            if (table == "waiter_notifications") migrationBuilder.Sql($"CREATE INDEX \"IX_{table}_RestaurantId_OrderId\" ON {table} (\"RestaurantId\", \"OrderId\");");
        }
        migrationBuilder.Sql("ALTER TABLE orders DROP CONSTRAINT \"AK_orders_RestaurantId_DiningTableId_Id\";");
        migrationBuilder.Sql("ALTER TABLE orders ALTER COLUMN \"DiningTableId\" DROP NOT NULL;");
        migrationBuilder.AddColumn<string>("OrderType", "orders", type: "character varying(16)", maxLength: 16, nullable: false, defaultValue: "DineIn");
        migrationBuilder.Sql("""
            CREATE FUNCTION s4_check_order_table_metadata() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                IF NOT EXISTS (SELECT 1 FROM orders o WHERE o."RestaurantId" = NEW."RestaurantId"
                    AND o."Id" = NEW."OrderId" AND o."DiningTableId" IS NOT DISTINCT FROM NEW."DiningTableId") THEN
                    RAISE EXCEPTION 'Order table metadata mismatch' USING ERRCODE = '23514';
                END IF;
                RETURN NEW;
            END $$;
            """);
        foreach (var table in Dependents)
            migrationBuilder.Sql($"CREATE TRIGGER s4_order_table_metadata BEFORE INSERT OR UPDATE ON {table} FOR EACH ROW EXECUTE FUNCTION s4_check_order_table_metadata();");
        migrationBuilder.AddCheckConstraint("CK_orders_type_table", "orders", "(\"OrderType\" = 'DineIn' AND \"DiningTableId\" IS NOT NULL) OR (\"OrderType\" = 'Takeaway' AND \"DiningTableId\" IS NULL AND \"SeatNumber\" IS NULL)");
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DO $$ BEGIN IF EXISTS (SELECT 1 FROM orders WHERE "OrderType" = 'Takeaway') THEN
                RAISE EXCEPTION 'Cannot remove takeaway order history'; END IF; END $$;
            """);
        foreach (var table in Dependents)
            migrationBuilder.Sql($"DROP TRIGGER s4_order_table_metadata ON {table};");
        migrationBuilder.Sql("DROP FUNCTION s4_check_order_table_metadata();");
        migrationBuilder.DropCheckConstraint("CK_orders_type_table", "orders");
        migrationBuilder.DropColumn("OrderType", "orders");
        migrationBuilder.Sql("ALTER TABLE orders ALTER COLUMN \"DiningTableId\" SET NOT NULL;");
        migrationBuilder.Sql("ALTER TABLE orders ADD CONSTRAINT \"AK_orders_RestaurantId_DiningTableId_Id\" UNIQUE (\"RestaurantId\", \"DiningTableId\", \"Id\");");
        foreach (var table in Dependents)
        {
            migrationBuilder.Sql($"ALTER TABLE {table} DROP CONSTRAINT \"FK_{table}_orders_RestaurantId_OrderId\";");
            migrationBuilder.Sql($"ALTER TABLE {table} ALTER COLUMN \"DiningTableId\" SET NOT NULL;");
            migrationBuilder.Sql($"ALTER TABLE {table} ADD CONSTRAINT \"FK_{table}_orders_RestaurantId_DiningTableId_OrderId\" FOREIGN KEY (\"RestaurantId\", \"DiningTableId\", \"OrderId\") REFERENCES orders (\"RestaurantId\", \"DiningTableId\", \"Id\") ON DELETE RESTRICT;");
            if (table == "waiter_notifications") migrationBuilder.Sql($"DROP INDEX \"IX_{table}_RestaurantId_OrderId\";");
            if (table != "order_change_audits") migrationBuilder.Sql($"CREATE INDEX \"IX_{table}_RestaurantId_DiningTableId_OrderId\" ON {table} (\"RestaurantId\", \"DiningTableId\", \"OrderId\");");
        }
    }
}
