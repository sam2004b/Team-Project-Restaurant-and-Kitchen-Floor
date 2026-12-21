
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Models;

namespace Restaurant.Api.Data
{
    public class RestaurantDbContext : IdentityDbContext<IdentityUser>
    {
        public RestaurantDbContext(
            DbContextOptions<RestaurantDbContext> options
        ) : base(options)
        {
        }

        public DbSet<Dish> Dishes => Set<Dish>();
        public DbSet<DishIngredient> DishIngredients =>
            Set<DishIngredient>();

        public DbSet<RestaurantAccount> Restaurants =>
            Set<RestaurantAccount>();

        public DbSet<StaffMembership> StaffMemberships =>
            Set<StaffMembership>();

        public DbSet<StaffInvitation> StaffInvitations =>
            Set<StaffInvitation>();

        public DbSet<StaffSession> StaffSessions =>
            Set<StaffSession>();

        // Global administrator sessions are not tied to a restaurant.
        public DbSet<PlatformAdminSession> PlatformAdminSessions =>
            Set<PlatformAdminSession>();

        public DbSet<RestaurantSettings> RestaurantSettings =>
            Set<RestaurantSettings>();

        public DbSet<Reservation> Reservations => Set<Reservation>();

        public DbSet<KitchenStation> KitchenStations => Set<KitchenStation>();

        public DbSet<CookStationAssignment> CookStationAssignments => Set<CookStationAssignment>();

        public DbSet<DishKitchenStationAssignment> DishKitchenStationAssignments =>
            Set<DishKitchenStationAssignment>();

        public DbSet<DiningTable> DiningTables =>
            Set<DiningTable>();

        public DbSet<TableStaffAssignment> TableStaffAssignments =>
            Set<TableStaffAssignment>();

        public DbSet<RestaurantOrder> Orders =>
            Set<RestaurantOrder>();

        public DbSet<RestaurantOrderItem> OrderItems =>
            Set<RestaurantOrderItem>();

        public DbSet<KitchenSubmission> KitchenSubmissions =>
            Set<KitchenSubmission>();

        public DbSet<WaiterNotification> WaiterNotifications =>
            Set<WaiterNotification>();

        public DbSet<OrderChangeAudit> OrderChangeAudits =>
            Set<OrderChangeAudit>();

        public DbSet<OrderHistoryEvent> OrderHistoryEvents =>
            Set<OrderHistoryEvent>();

        public DbSet<Bill> Bills => Set<Bill>();

        public DbSet<PaymentRecord> PaymentRecords => Set<PaymentRecord>();

        protected override void OnModelCreating(
            ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Dish>(entity =>
            {
                entity.ToTable("dishes", table =>
                {
                    table.HasCheckConstraint(
                        "CK_dishes_price_positive",
                        "\"Price\" > 0");

                    table.HasCheckConstraint(
                        "CK_dishes_name_not_blank",
                        "length(btrim(\"Name\")) > 0");
                    table.HasCheckConstraint(
                        "CK_dishes_lunch_price_positive",
                        "\"LunchPrice\" IS NULL OR \"LunchPrice\" > 0");

                    table.HasCheckConstraint(
                        "CK_dishes_lunch_rule_consistent",
                        "(\"LunchPrice\" IS NULL AND \"LunchStartTime\" IS NULL " +
                        "AND \"LunchEndTime\" IS NULL AND \"LunchDays\" IS NULL) OR " +
                        "(\"LunchPrice\" IS NOT NULL AND \"LunchStartTime\" IS NOT NULL " +
                        "AND \"LunchEndTime\" IS NOT NULL AND \"LunchDays\" IS NOT NULL " +
                        "AND \"LunchEndTime\" > \"LunchStartTime\" " +
                        "AND cardinality(\"LunchDays\") BETWEEN 1 AND 7 " +
                        "AND \"LunchDays\" <@ ARRAY[1,2,3,4,5,6,7])");
                });

                entity.HasKey(d => d.Id);

                entity.Property(d => d.Name)
                    .IsRequired()
                    .HasMaxLength(150);

                entity.Property(d => d.Price)
                    .HasPrecision(10, 2);

                entity.Property(d => d.Category)
                    .HasMaxLength(80);

                entity.Property(d => d.IsAvailable)
                    .HasDefaultValue(true);

                entity.Property(d => d.ImageUrl)
                    .HasMaxLength(500);

                entity.Property(d => d.LunchPrice).HasPrecision(10, 2);
                entity.Property(d => d.LunchStartTime).HasColumnType("time without time zone");
                entity.Property(d => d.LunchEndTime).HasColumnType("time without time zone");
            });

            modelBuilder.Entity<DishIngredient>(entity =>
            {
                entity.ToTable("dish_ingredients");

                entity.HasKey(i => i.Id);

                entity.Property(i => i.Name)
                    .IsRequired()
                    .HasMaxLength(150);

                entity.HasOne(i => i.Dish)
                    .WithMany(d => d.Ingredients)
                    .HasForeignKey(i => i.DishId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(i => i.DishId);
            });

            modelBuilder.Entity<RestaurantAccount>(entity =>
            {
                entity.ToTable("restaurants", table =>
                {
                    table.HasCheckConstraint(
                        "CK_restaurants_name_not_blank",
                        "length(btrim(\"Name\")) > 0");

                    table.HasCheckConstraint(
                        "CK_restaurants_address_not_blank",
                        "length(btrim(\"Address\")) > 0");
                });

                entity.HasKey(r => r.Id);

                entity.Property(r => r.Name)
                    .IsRequired()
                    .HasMaxLength(150);

                entity.Property(r => r.Address)
                    .IsRequired()
                    .HasMaxLength(300);

                entity.Property(r => r.TimeZoneId).HasMaxLength(100).HasDefaultValue("Asia/Tomsk");

                entity.Property(r => r.NormalizedName)
                    .HasMaxLength(150)
                    .HasComputedColumnSql(
                        "upper(btrim(\"Name\"))",
                        stored: true);

                entity.HasIndex(r => r.NormalizedName)
                    .IsUnique();
            });

            modelBuilder.Entity<StaffMembership>(entity =>
            {
                entity.ToTable("staff_memberships", table =>
                {
                    entity.HasCheckConstraint(
                        "CK_staff_memberships_role",
                        "\"Role\" IN ('Administrator', 'Waiter', " +
                        "'Chef', 'Reception Manager')");

                    entity.HasCheckConstraint(
                        "CK_staff_memberships_status",
                        "\"Status\" IN ('Active', 'Revoked')");
                });

                entity.HasKey(m => m.Id);

                entity.Property(m => m.UserId)
                    .IsRequired();

                entity.Property(m => m.Role)
                    .IsRequired()
                    .HasMaxLength(32);

                entity.Property(m => m.Status)
                    .HasConversion<string>()
                    .IsRequired()
                    .HasMaxLength(20);

                entity.HasOne(m => m.Restaurant)
                    .WithMany(r => r.StaffMembers)
                    .HasForeignKey(m => m.RestaurantId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(m => m.User)
                    .WithMany()
                    .HasForeignKey(m => m.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(m => new
                {
                    m.RestaurantId,
                    m.UserId
                }).IsUnique();
            });

            modelBuilder.Entity<StaffInvitation>(entity =>
            {
                entity.ToTable("staff_invitations", table =>
                {
                    entity.HasCheckConstraint(
                        "CK_staff_invitations_email_not_blank",
                        "length(btrim(\"Email\")) > 0");

                    entity.HasCheckConstraint(
                        "CK_staff_invitations_role",
                        "\"Role\" IN ('Administrator', 'Waiter', " +
                        "'Chef', 'Reception Manager')");

                    entity.HasCheckConstraint(
                        "CK_staff_invitations_status",
                        "\"Status\" IN ('Pending', 'Accepted', 'Revoked')");
                });

                entity.HasKey(i => i.Id);

                entity.Property(i => i.Email)
                    .IsRequired()
                    .HasMaxLength(256);

                entity.Property(i => i.NormalizedEmail)
                    .HasMaxLength(256)
                    .HasComputedColumnSql(
                        "upper(btrim(\"Email\"))",
                        stored: true);

                entity.Property(i => i.Role)
                    .IsRequired()
                    .HasMaxLength(32);

                entity.Property(i => i.Status)
                    .HasConversion<string>()
                    .IsRequired()
                    .HasMaxLength(20);

                entity.HasOne(i => i.Restaurant)
                    .WithMany(r => r.Invitations)
                    .HasForeignKey(i => i.RestaurantId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(i => new
                {
                    i.RestaurantId,
                    i.NormalizedEmail
                })
                .IsUnique()
                .HasFilter("\"Status\" = 'Pending'");

                entity.Property(i => i.TokenHash)
                    .HasMaxLength(64);

                entity.HasIndex(i => i.TokenHash)
                    .IsUnique()
                    .HasFilter("\"TokenHash\" IS NOT NULL");
            });

            // S2-US7-T01: revocable, restaurant-scoped Identity sessions.
            modelBuilder.Entity<StaffSession>(entity =>
            {
                entity.ToTable("staff_sessions", table =>
                {
                    table.HasCheckConstraint(
                        "CK_staff_sessions_expiry",
                        "\"ExpiresAtUtc\" > \"CreatedAtUtc\"");
                });

                entity.HasKey(s => s.Id);
                entity.Property(s => s.UserId).IsRequired();
                entity.Property(s => s.CreatedAtUtc).IsRequired();
                entity.Property(s => s.ExpiresAtUtc).IsRequired();

                entity.HasOne(s => s.User)
                    .WithMany()
                    .HasForeignKey(s => s.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                // A session's restaurant must be the membership's restaurant.
                entity.HasOne(s => s.StaffMembership)
                    .WithMany()
                    .HasForeignKey(s => new
                    {
                        s.RestaurantId,
                        s.StaffMembershipId
                    })
                    .HasPrincipalKey(m => new
                    {
                        m.RestaurantId,
                        m.Id
                    })
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(s => new
                {
                    s.UserId,
                    s.RevokedAtUtc
                });

                entity.HasIndex(s => new
                {
                    s.RestaurantId,
                    s.StaffMembershipId
                });
            });

            // Global administrator sessions are platform-wide and are
            // deliberately not linked to a restaurant or staff membership.
            modelBuilder.Entity<PlatformAdminSession>(entity =>
            {
                entity.ToTable("platform_admin_sessions", table =>
                {
                    table.HasCheckConstraint(
                        "CK_platform_admin_sessions_expiry",
                        "\"ExpiresAtUtc\" > \"CreatedAtUtc\"");
                });

                entity.HasKey(s => s.Id);

                entity.Property(s => s.UserId)
                    .IsRequired();

                entity.Property(s => s.CreatedAtUtc)
                    .IsRequired();

                entity.Property(s => s.ExpiresAtUtc)
                    .IsRequired();

                entity.HasOne(s => s.User)
                    .WithMany()
                    .HasForeignKey(s => s.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(s => new
                {
                    s.UserId,
                    s.RevokedAtUtc
                });
            });

            modelBuilder.Entity<RestaurantSettings>(entity =>
            {
                entity.ToTable("restaurant_settings", table =>
                {
                    entity.HasCheckConstraint(
                        "CK_restaurant_settings_default_seats_positive",
                        "\"DefaultSeatCapacity\" > 0");
                });

                // One settings record per restaurant.
                entity.HasKey(s => s.RestaurantId);

                entity.Property(s => s.DefaultSeatCapacity)
                    .IsRequired();

                entity.Property(s => s.UpdatedAtUtc)
                    .IsRequired();

                entity.HasOne(s => s.Restaurant)
                    .WithOne()
                    .HasForeignKey<RestaurantSettings>(
                        s => s.RestaurantId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<KitchenStation>(entity =>
            {
                entity.ToTable("kitchen_stations", table =>
                    table.HasCheckConstraint("CK_kitchen_stations_name_not_blank",
                        "length(btrim(\"Name\")) > 0"));

                entity.HasKey(s => s.Id);
                // Future dish/assignment FKs must include RestaurantId and use Restrict.
                entity.HasAlternateKey(s => new { s.RestaurantId, s.Id });
                entity.Property(s => s.Name).IsRequired().HasMaxLength(KitchenStation.MaxNameLength);
                entity.Property(s => s.NormalizedName).IsRequired()
                    .HasMaxLength(KitchenStation.MaxNameLength)
                    .HasComputedColumnSql("upper(btrim(\"Name\"))", stored: true);
                entity.HasIndex(s => new { s.RestaurantId, s.NormalizedName })
                    .IsUnique().HasDatabaseName(KitchenStation.UniqueNameIndex);
                entity.HasOne(s => s.Restaurant).WithMany()
                    .HasForeignKey(s => s.RestaurantId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<CookStationAssignment>(entity =>
            {
                entity.ToTable("cook_station_assignments");
                entity.HasKey(a => new { a.RestaurantId, a.StaffMembershipId });
                entity.HasOne(a => a.StaffMembership).WithMany()
                    .HasForeignKey(a => new { a.RestaurantId, a.StaffMembershipId })
                    .HasPrincipalKey(m => new { m.RestaurantId, m.Id })
                    .OnDelete(DeleteBehavior.Restrict)
                    .HasConstraintName("FK_cook_station_membership");
                entity.HasOne(a => a.KitchenStation).WithMany()
                    .HasForeignKey(a => new { a.RestaurantId, a.KitchenStationId })
                    .HasPrincipalKey(s => new { s.RestaurantId, s.Id })
                    .OnDelete(DeleteBehavior.Restrict)
                    .HasConstraintName("FK_cook_station_station");
                entity.HasIndex(a => new { a.RestaurantId, a.KitchenStationId });
            });

            modelBuilder.Entity<DishKitchenStationAssignment>(entity =>
            {
                entity.ToTable("dish_kitchen_station_assignments");
                entity.HasKey(a => new { a.RestaurantId, a.DishId });
                entity.HasOne(a => a.Restaurant).WithMany()
                    .HasForeignKey(a => a.RestaurantId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(a => a.Dish).WithMany()
                    .HasForeignKey(a => a.DishId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(a => a.KitchenStation).WithMany()
                    .HasForeignKey(a => new { a.RestaurantId, a.KitchenStationId })
                    .HasPrincipalKey(s => new { s.RestaurantId, s.Id })
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasIndex(a => new { a.RestaurantId, a.KitchenStationId });
            });

            modelBuilder.Entity<DiningTable>(entity =>
            {
                entity.ToTable("dining_tables", table =>
                {
                    entity.HasCheckConstraint(
                        "CK_dining_tables_number_positive",
                        "\"TableNumber\" > 0");

                    entity.HasCheckConstraint(
                        "CK_dining_tables_seats_positive",
                        "\"SeatCount\" > 0");
                });

                entity.HasKey(t => t.Id);

                entity.Property(t => t.TableNumber)
                    .IsRequired();

                entity.Property(t => t.SeatCount)
                    .IsRequired();

                entity.Property(t => t.IsActive)
                    .HasDefaultValue(true);

                entity.HasOne(t => t.Restaurant)
                    .WithMany()
                    .HasForeignKey(t => t.RestaurantId)
                    .OnDelete(DeleteBehavior.Cascade);

                // Table numbers must be unique inside each restaurant.
                entity.HasIndex(t => new
                {
                    t.RestaurantId,
                    t.TableNumber
                }).IsUnique();
            });

            modelBuilder.Entity<Reservation>(entity =>
            {
                entity.ToTable("reservations", table =>
                {
                    table.HasCheckConstraint("CK_reservations_period", "\"EndsAtUtc\" > \"StartsAtUtc\"");
                    table.HasCheckConstraint("CK_reservations_party_size", "\"PartySize\" > 0");
                    table.HasCheckConstraint("CK_reservations_status", "\"Status\" IN ('Confirmed', 'Cancelled', 'Completed')");
                });
                entity.HasKey(r => r.Id);
                entity.Property(r => r.Status).IsRequired().HasMaxLength(16);
                entity.HasOne(r => r.DiningTable).WithMany()
                    .HasForeignKey(r => new { r.RestaurantId, r.DiningTableId })
                    .HasPrincipalKey(t => new { t.RestaurantId, t.Id })
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasIndex(r => new { r.RestaurantId, r.DiningTableId, r.StartsAtUtc });
            });

            modelBuilder.Entity<TableStaffAssignment>(entity =>
            {
                entity.ToTable("table_staff_assignments");

                entity.HasKey(a => a.Id);

                entity.Property(a => a.AssignedAtUtc)
                    .IsRequired();

                // Each table can have only one current staff assignment.
                entity.HasIndex(a => a.DiningTableId)
                    .IsUnique();

                // The assignment must reference a table belonging to
                // the same restaurant.
                entity.HasOne(a => a.DiningTable)
                    .WithOne(t => t.StaffAssignment)
                    .HasForeignKey<TableStaffAssignment>(
                        a => new
                        {
                            a.RestaurantId,
                            a.DiningTableId
                        })
                    .HasPrincipalKey<DiningTable>(
                        t => new
                        {
                            t.RestaurantId,
                            t.Id
                        })
                    .OnDelete(DeleteBehavior.Cascade);

                // The assigned employee membership must belong
                // to that same restaurant.
                entity.HasOne(a => a.StaffMembership)
                    .WithMany()
                    .HasForeignKey(a => new
                    {
                        a.RestaurantId,
                        a.StaffMembershipId
                    })
                    .HasPrincipalKey(m => new
                    {
                        m.RestaurantId,
                        m.Id
                    })
                    .OnDelete(DeleteBehavior.Restrict);

                // Efficient lookup of an employee's tables.
                entity.HasIndex(a => new
                {
                    a.RestaurantId,
                    a.StaffMembershipId
                });
            });

            modelBuilder.Entity<RestaurantOrder>(entity =>
            {
                entity.HasKey(o => o.Id);

                entity.Property(o => o.CreatedAtUtc)
                    .IsRequired();

                // Older US-8 order headers become Legacy when this
                // migration adds the non-null column.
                // New orders explicitly set Open.
                entity.Property(o => o.Status)
                    .IsRequired()
                    .HasMaxLength(16)
                    .HasDefaultValue(RestaurantOrderStates.Legacy);

                entity.Property(o => o.OrderType).IsRequired().HasMaxLength(16).HasDefaultValue(RestaurantOrderTypes.DineIn);

                entity.ToTable("orders", table =>
                {
                    table.HasCheckConstraint("CK_orders_type_table",
                        "(\"OrderType\" = 'DineIn' AND \"DiningTableId\" IS NOT NULL) OR (\"OrderType\" = 'Takeaway' AND \"DiningTableId\" IS NULL AND \"SeatNumber\" IS NULL)");
                    table.HasCheckConstraint("CK_orders_state",
                        "\"Status\" IN ('Legacy', 'Open', 'Sent', 'Closed', 'Cancelled')");

                    table.HasCheckConstraint("CK_orders_seat_number",
                        "\"SeatNumber\" IS NULL OR \"SeatNumber\" > 0");

                    // Cancelled orders can be unsent drafts (no SentAtUtc) or
                    // previously submitted orders (with SentAtUtc).
                    table.HasCheckConstraint("CK_orders_sent_consistency",
                        "(\"Status\" IN ('Sent', 'Closed') AND \"SentAtUtc\" IS NOT NULL) " +
                        "OR (\"Status\" IN ('Legacy', 'Open') AND \"SentAtUtc\" IS NULL) " +
                        "OR \"Status\" = 'Cancelled'");

                    table.HasCheckConstraint("CK_orders_paid_consistency",
                        "(\"Status\" = 'Closed' AND \"PaidAtUtc\" IS NOT NULL) " +
                        "OR (\"Status\" <> 'Closed' AND \"PaidAtUtc\" IS NULL)");

                    table.HasCheckConstraint("CK_orders_sent_after_created",
                        "\"SentAtUtc\" IS NULL OR \"SentAtUtc\" >= \"CreatedAtUtc\"");
                });

                entity.HasIndex(o => new
                {
                    o.RestaurantId,
                    o.DiningTableId
                })
                    .HasDatabaseName("IX_orders_active_by_table")
                    .HasFilter("\"Status\" IN ('Open', 'Sent')");

                entity.HasIndex(o => new
                {
                    o.RestaurantId,
                    o.DiningTableId,
                    o.SeatNumber
                })
                    .IsUnique()
                    .HasDatabaseName("UX_orders_one_active_per_seat")
                    .HasFilter("\"SeatNumber\" IS NOT NULL AND \"Status\" IN ('Open', 'Sent')");

                // Order and table must belong to the same restaurant.
                entity.HasOne(o => o.DiningTable)
                    .WithMany()
                    .HasForeignKey(o => new
                    {
                        o.RestaurantId,
                        o.DiningTableId
                    })
                    .HasPrincipalKey(t => new
                    {
                        t.RestaurantId,
                        t.Id
                    })
                    .OnDelete(DeleteBehavior.Restrict);

                // Original waiter membership must belong to the same restaurant.
                entity.HasOne(o => o.CreatedByStaffMembership)
                    .WithMany()
                    .HasForeignKey(o => new
                    {
                        o.RestaurantId,
                        o.CreatedByStaffMembershipId
                    })
                    .HasPrincipalKey(m => new
                    {
                        m.RestaurantId,
                        m.Id
                    })
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(o => new
                {
                    o.RestaurantId,
                    o.DiningTableId,
                    o.CreatedAtUtc
                });

                entity.HasIndex(o => new { o.RestaurantId, o.CreatedAtUtc })
                    .HasDatabaseName("IX_orders_restaurant_created");

                // Chef feed: filter by restaurant and stream orders by send time.
                // Unlike the active-table index, includes paid/closed orders.
                entity.HasIndex(o => new
                {
                    o.RestaurantId,
                    o.SentAtUtc,
                    o.Id
                })
                    .HasDatabaseName("IX_orders_restaurant_sent_id")
                    .HasFilter("\"SentAtUtc\" IS NOT NULL");
            });

            // S3-US14-T01: audit is separate from mutable order lines.
            // A line can be removed later without erasing its original details.
            modelBuilder.Entity<OrderChangeAudit>(entity =>
            {
                entity.ToTable("order_change_audits", table =>
                {
                    table.HasCheckConstraint("CK_order_change_audits_type",
                        "\"ChangeType\" IN ('Amended', 'Cancelled')");
                    table.HasCheckConstraint("CK_order_change_audits_reason",
                        "length(btrim(\"Reason\")) > 0");
                    table.HasCheckConstraint("CK_order_change_audits_item",
                        "\"OrderItemId\" IS NULL OR \"OrderItemId\" > 0");
                    table.HasCheckConstraint("CK_order_change_audits_snapshots",
                        "jsonb_typeof(\"BeforeSnapshotJson\") = 'object' " +
                        "AND ((\"ChangeType\" = 'Amended' AND " +
                        "\"AfterSnapshotJson\" IS NOT NULL AND " +
                        "jsonb_typeof(\"AfterSnapshotJson\") = 'object') " +
                        "OR (\"ChangeType\" = 'Cancelled' AND " +
                        "\"AfterSnapshotJson\" IS NULL))");
                });

                entity.HasKey(a => a.Id);
                entity.Property(a => a.ChangeType).IsRequired().HasMaxLength(16);
                entity.Property(a => a.Reason).IsRequired().HasMaxLength(500);
                entity.Property(a => a.ChangedAtUtc).IsRequired();
                entity.Property(a => a.BeforeSnapshotJson)
                    .IsRequired().HasColumnType("jsonb");
                entity.Property(a => a.AfterSnapshotJson).HasColumnType("jsonb");

                // Existing composite alternate key on orders verifies both
                // restaurant and historical dining table.
                entity.HasOne(a => a.Order)
                    .WithMany()
                    .HasForeignKey(a => new
                    {
                        a.RestaurantId, a.OrderId
                    })
                    .HasPrincipalKey(o => new
                    {
                        o.RestaurantId, o.Id
                    })
                    .OnDelete(DeleteBehavior.Restrict);

                // The actor must be a membership of the same restaurant.
                entity.HasOne(a => a.ChangedByStaffMembership)
                    .WithMany()
                    .HasForeignKey(a => new
                    {
                        a.RestaurantId, a.ChangedByStaffMembershipId
                    })
                    .HasPrincipalKey(m => new { m.RestaurantId, m.Id })
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(a => new
                {
                    a.RestaurantId, a.OrderId, a.ChangedAtUtc, a.Id
                }).HasDatabaseName("IX_order_change_audits_order_history");

                entity.HasIndex(a => new
                {
                    a.RestaurantId, a.ChangedByStaffMembershipId, a.ChangedAtUtc
                }).HasDatabaseName("IX_order_change_audits_actor_history");
            });

            // S3-US16-T01: general order lifecycle history, separate from
            // the specialized amendment/cancellation audit in S3-US14-T01.
            modelBuilder.Entity<OrderHistoryEvent>(entity =>
            {
                entity.ToTable("order_history_events", table =>
                {
                    table.HasCheckConstraint(
                        "CK_order_history_events_type_not_blank",
                        "length(btrim(\"EventType\")) > 0");

                    table.HasCheckConstraint(
                        "CK_order_history_events_item_positive",
                        "\"OrderItemId\" IS NULL OR \"OrderItemId\" > 0");

                    table.HasCheckConstraint(
                        "CK_order_history_events_values",
                        "(\"BeforeValueJson\" IS NOT NULL OR \"AfterValueJson\" IS NOT NULL) " +
                        "AND (\"BeforeValueJson\" IS NULL OR " +
                        "jsonb_typeof(\"BeforeValueJson\") = 'object') " +
                        "AND (\"AfterValueJson\" IS NULL OR " +
                        "jsonb_typeof(\"AfterValueJson\") = 'object')");
                });

                entity.HasKey(e => e.Id);
                entity.Property(e => e.EventType)
                    .IsRequired().HasMaxLength(64);
                entity.Property(e => e.OccurredAtUtc).IsRequired();
                entity.Property(e => e.BeforeValueJson).HasColumnType("jsonb");
                entity.Property(e => e.AfterValueJson).HasColumnType("jsonb");

                // Restaurant and table must match the historical order.
                entity.HasOne(e => e.Order)
                    .WithMany()
                    .HasForeignKey(e => new
                    {
                        e.RestaurantId, e.OrderId
                    })
                    .HasPrincipalKey(o => new
                    {
                        o.RestaurantId, o.Id
                    })
                    .OnDelete(DeleteBehavior.Restrict);

                // The actor must belong to the same restaurant.
                entity.HasOne(e => e.ActorStaffMembership)
                    .WithMany()
                    .HasForeignKey(e => new
                    {
                        e.RestaurantId, e.ActorStaffMembershipId
                    })
                    .HasPrincipalKey(m => new { m.RestaurantId, m.Id })
                    .OnDelete(DeleteBehavior.Restrict);

                // History by order and by actor, always restaurant-scoped.
                entity.HasIndex(e => new
                {
                    e.RestaurantId, e.OrderId, e.OccurredAtUtc, e.Id
                }).HasDatabaseName("IX_order_history_events_order_timeline");

                entity.HasIndex(e => new
                {
                    e.RestaurantId, e.ActorStaffMembershipId, e.OccurredAtUtc
                }).HasDatabaseName("IX_order_history_events_actor_timeline");
            });

            // S3-US15-T01: one durable bill per order (NOT per table).
            modelBuilder.Entity<Bill>(entity =>
            {
                entity.ToTable("bills", table =>
                {
                    table.HasCheckConstraint("CK_bills_amounts_nonnegative",
                        "\"SubtotalAmount\" >= 0 AND \"TaxAmount\" >= 0 AND " +
                        "\"DiscountAmount\" >= 0 AND \"TotalAmount\" >= 0");
                    table.HasCheckConstraint("CK_bills_total_consistency",
                        "\"TotalAmount\" = \"SubtotalAmount\" + \"TaxAmount\" - \"DiscountAmount\" " +
                        "AND \"DiscountAmount\" <= \"SubtotalAmount\" + \"TaxAmount\"");
                    table.HasCheckConstraint("CK_bills_currency_code",
                        "\"CurrencyCode\" ~ '^[A-Z]{3}$'");
                });

                entity.HasKey(b => b.Id);
                entity.Property(b => b.SplitAllocationsJson).HasColumnType("jsonb");
                entity.Property(b => b.CurrencyCode).IsRequired().HasMaxLength(3);
                entity.Property(b => b.SubtotalAmount).HasPrecision(12, 2);
                entity.Property(b => b.TaxAmount).HasPrecision(12, 2).HasDefaultValue(0m);
                entity.Property(b => b.DiscountAmount).HasPrecision(12, 2).HasDefaultValue(0m);
                entity.Property(b => b.TotalAmount).HasPrecision(12, 2);
                entity.Property(b => b.CreatedAtUtc).IsRequired();

                // Tenant AND table must match the parent order.
                entity.HasOne(b => b.Order)
                    .WithMany()
                    .HasForeignKey(b => new { b.RestaurantId, b.OrderId })
                    .HasPrincipalKey(o => new { o.RestaurantId, o.Id })
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(b => new { b.RestaurantId, b.OrderId })
                    .IsUnique()
                    .HasDatabaseName("UX_bills_restaurant_order");
                entity.HasIndex(b => new { b.RestaurantId, b.DiningTableId, b.CreatedAtUtc })
                    .HasDatabaseName("IX_bills_restaurant_table_created");
            });

            // Payments are append-only events, including any refund entries.
            modelBuilder.Entity<PaymentRecord>(entity =>
            {
                entity.ToTable("payment_records", table =>
                {
                    table.HasCheckConstraint("CK_payment_records_amount_positive",
                        "\"Amount\" > 0");
                    table.HasCheckConstraint("CK_payment_records_kind",
                        "\"Kind\" IN ('Payment', 'Refund')");
                    table.HasCheckConstraint("CK_payment_records_method",
                        "\"Method\" IN ('Cash', 'Card', 'Other')");
                    table.HasCheckConstraint("CK_payment_records_reference",
                        "\"ExternalReference\" IS NULL OR length(btrim(\"ExternalReference\")) > 0");
                });

                entity.HasKey(p => p.Id);
                entity.Property(p => p.Kind).IsRequired().HasMaxLength(16);
                entity.Property(p => p.Method).IsRequired().HasMaxLength(16);
                entity.Property(p => p.Amount).HasPrecision(12, 2);
                entity.Property(p => p.ExternalReference).HasMaxLength(120);
                entity.Property(p => p.RecordedAtUtc).IsRequired();

                // Financial records can only attach to a bill from the same restaurant.
                entity.HasOne(p => p.Bill)
                    .WithMany(b => b.Payments)
                    .HasForeignKey(p => new { p.RestaurantId, p.BillId })
                    .HasPrincipalKey(b => new { b.RestaurantId, b.Id })
                    .OnDelete(DeleteBehavior.Restrict);

                // Actor must also belong to the same restaurant.
                entity.HasOne(p => p.RecordedByStaffMembership)
                    .WithMany()
                    .HasForeignKey(p => new { p.RestaurantId, p.RecordedByStaffMembershipId })
                    .HasPrincipalKey(m => new { m.RestaurantId, m.Id })
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(p => new { p.RestaurantId, p.RecordedAtUtc })
                    .HasDatabaseName("IX_payment_records_restaurant_recorded");
                entity.HasIndex(p => new { p.RestaurantId, p.BillId, p.RecordedAtUtc, p.Id })
                    .HasDatabaseName("IX_payment_records_bill_history");
                entity.HasIndex(p => new { p.RestaurantId, p.ExternalReference })
                    .IsUnique()
                    .HasFilter("\"ExternalReference\" IS NOT NULL")
                    .HasDatabaseName("UX_payment_records_external_reference");
            });

            modelBuilder.Entity<RestaurantOrderItem>(entity =>
            {
                entity.ToTable("order_items", table =>
                {
                    entity.HasCheckConstraint("CK_order_items_quantity_positive",
                        "\"Quantity\" > 0");

                    entity.HasCheckConstraint("CK_order_items_price_positive",
                        "\"UnitPriceSnapshot\" > 0");

                    entity.HasCheckConstraint("CK_order_items_sequence_positive",
                        "\"SequenceNumber\" > 0");

                    entity.HasCheckConstraint("CK_order_items_service_status",
                        "\"ServiceStatus\" IN ('Unserved', 'Served')");

                    // Only ready, submitted lines can be served.
                    table.HasCheckConstraint("CK_order_items_service_consistency",
                        "(\"ServiceStatus\" = 'Unserved' AND \"ServedAtUtc\" IS NULL) " +
                        "OR (\"ServiceStatus\" = 'Served' AND \"ServedAtUtc\" IS NOT NULL " +
                        "AND \"PreparationStatus\" = 'Ready' " +
                        "AND \"KitchenSubmissionId\" IS NOT NULL " +
                        "AND \"ReadyAtUtc\" IS NOT NULL " +
                        "AND \"ServedAtUtc\" >= \"ReadyAtUtc\")");

                    table.HasCheckConstraint("CK_order_items_preparation_status",
                        "\"PreparationStatus\" IN ('Pending', 'Preparing', 'Ready')");

                    // Draft items must not show kitchen progress.
                    table.HasCheckConstraint("CK_order_items_preparation_requires_submission",
                        "\"KitchenSubmissionId\" IS NOT NULL " +
                        "OR \"PreparationStatus\" = 'Pending'");

                    // Timestamp requirements are checked per line, not per order.
                    table.HasCheckConstraint("CK_order_items_preparation_timestamps",
                        "(\"PreparationStatus\" = 'Pending' AND " +
                        "\"PreparationStartedAtUtc\" IS NULL AND \"ReadyAtUtc\" IS NULL) " +
                        "OR (\"PreparationStatus\" = 'Preparing' AND " +
                        "\"PreparationStartedAtUtc\" IS NOT NULL AND \"ReadyAtUtc\" IS NULL) " +
                        "OR (\"PreparationStatus\" = 'Ready' AND " +
                        "\"PreparationStartedAtUtc\" IS NOT NULL AND \"ReadyAtUtc\" IS NOT NULL " +
                        "AND \"ReadyAtUtc\" >= \"PreparationStartedAtUtc\")");
                });

                entity.HasKey(i => i.Id);

                entity.Property(i => i.Quantity).IsRequired();
                entity.Property(i => i.SequenceNumber).IsRequired();
                entity.Property(i => i.PreparationStatus)
                    .IsRequired()
                    .HasMaxLength(16)
                    .HasDefaultValue(DishPreparationStates.Pending);
                entity.Property(i => i.PreparationStartedAtUtc);
                entity.Property(i => i.ReadyAtUtc);
                entity.Property(i => i.ServiceStatus)
                    .IsRequired()
                    .HasMaxLength(16)
                    .HasDefaultValue(DishServiceStates.Unserved);
                entity.Property(i => i.ServedAtUtc);
                entity.Property(i => i.SpecialRequest).HasMaxLength(500);

                entity.Property(i => i.DishNameSnapshot)
                    .IsRequired()
                    .HasMaxLength(150);

                entity.Property(i => i.UnitPriceSnapshot)
                    .HasPrecision(10, 2);

                entity.Property(i => i.CreatedAtUtc).IsRequired();

                entity.HasOne(i => i.Order)
                    .WithMany(o => o.Items)
                    .HasForeignKey(i => i.OrderId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(i => i.Dish)
                    .WithMany()
                    .HasForeignKey(i => i.DishId)
                    .OnDelete(DeleteBehavior.Restrict);

                // A submitted line can reference only a batch of the SAME
                // order; this also prevents cross-restaurant ticket mixing.
                entity.HasOne(i => i.KitchenSubmission)
                    .WithMany(s => s.Items)
                    .HasForeignKey(i => new { i.OrderId, i.KitchenSubmissionId })
                    .HasPrincipalKey(s => new { s.OrderId, s.Id })
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(i => i.OrderId);
                entity.HasIndex(i => i.DishId);
                entity.HasIndex(i => new { i.OrderId, i.KitchenSubmissionId });
                entity.HasIndex(i => new { i.OrderId, i.SequenceNumber })
                    .IsUnique()
                    .HasDatabaseName("UX_order_items_order_sequence");
            });

            modelBuilder.Entity<KitchenSubmission>(entity =>
            {
                entity.ToTable("kitchen_submissions", table =>
                {
                    table.HasCheckConstraint("CK_kitchen_submissions_sequence_positive",
                        "\"SequenceNumber\" > 0");
                });

                entity.HasKey(s => s.Id);
                entity.Property(s => s.RestaurantId).IsRequired();
                entity.Property(s => s.SequenceNumber).IsRequired();
                entity.Property(s => s.SentAtUtc).IsRequired();

                // Tenant-safe composite FK, backed by a unique alternate key.
                entity.HasOne(s => s.Order)
                    .WithMany(o => o.KitchenSubmissions)
                    .HasForeignKey(s => new { s.RestaurantId, s.OrderId })
                    .HasPrincipalKey(o => new { o.RestaurantId, o.Id })
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(s => new { s.OrderId, s.SequenceNumber })
                    .IsUnique()
                    .HasDatabaseName("UX_kitchen_submissions_order_sequence");

                // Efficient ordered feed for a single restaurant.
                entity.HasIndex(s => new { s.RestaurantId, s.SentAtUtc, s.Id })
                    .HasDatabaseName("IX_kitchen_submissions_restaurant_sent_id");
            });

            // S3-US13-T01: persistent unread/read notifications per waiter + dish.
            modelBuilder.Entity<WaiterNotification>(entity =>
            {
                entity.ToTable("waiter_notifications", table =>
                {
                    entity.HasCheckConstraint("CK_waiter_notifications_read_after_created",
                        "\"ReadAtUtc\" IS NULL OR \"ReadAtUtc\" >= \"CreatedAtUtc\"");
                });

                entity.HasKey(n => n.Id);
                entity.Property(n => n.CreatedAtUtc).IsRequired();
                entity.Property(n => n.ReadAtUtc);
                entity.Ignore(n => n.IsRead);

                // This composite FK guarantees both restaurant AND table match
                // the parent order; using two independent FKs is insufficient.
                entity.HasOne(n => n.Order)
                    .WithMany()
                    .HasForeignKey(n => new
                    {
                        n.RestaurantId, n.OrderId
                    })
                    .HasPrincipalKey(o => new
                    {
                        o.RestaurantId, o.Id
                    })
                    .OnDelete(DeleteBehavior.Restrict);

                // Optional legacy item reference. New notifications are order-level.
                entity.HasOne(n => n.OrderItem)
                    .WithMany()
                    .HasForeignKey(n => new { n.OrderId, n.OrderItemId })
                    .HasPrincipalKey(i => new { i.OrderId, i.Id })
                    .OnDelete(DeleteBehavior.Restrict);

                // Recipient must be a membership in the SAME restaurant.
                // Role/active assignment is validated by the later write API.
                entity.HasOne(n => n.WaiterStaffMembership)
                    .WithMany()
                    .HasForeignKey(n => new
                    {
                        n.RestaurantId, n.WaiterStaffMembershipId
                    })
                    .HasPrincipalKey(m => new { m.RestaurantId, m.Id })
                    .OnDelete(DeleteBehavior.Restrict);

                // Repeated readiness updates must not create duplicates.
                // Reassignment may create one new entry for another waiter.
                entity.HasIndex(n => new { n.OrderId, n.WaiterStaffMembershipId })
                    .IsUnique()
                    .HasDatabaseName("UX_waiter_notifications_order_waiter");

                // Fast tenant-scoped unread inbox; historic/read rows remain
                // available through the existing key FKs.
                entity.HasIndex(n => new
                {
                    n.RestaurantId, n.WaiterStaffMembershipId,
                    n.CreatedAtUtc, n.Id
                })
                    .HasFilter("\"ReadAtUtc\" IS NULL")
                    .HasDatabaseName("IX_waiter_notifications_unread_inbox");
            });
        }
    }
}
