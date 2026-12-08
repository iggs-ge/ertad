using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Ertad.Data.Migrations
{
    /// <inheritdoc />
    public partial class Cycle5 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_wishes_from_shop_price",
                table: "wishes");

            migrationBuilder.DropCheckConstraint(
                name: "ck_subscription_items_from_shop_price",
                table: "subscription_items");

            migrationBuilder.DropIndex(
                name: "ix_problems_household_id",
                table: "problems");

            migrationBuilder.DropIndex(
                name: "ix_orders_code",
                table: "orders");

            migrationBuilder.DropCheckConstraint(
                name: "ck_orders_refunded",
                table: "orders");

            migrationBuilder.AddColumn<string>(
                name: "limit_from",
                table: "wishes",
                type: "text",
                nullable: false,
                defaultValue: "Typed");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "recovery_at",
                table: "users",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "recovery_hash",
                table: "users",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "account_ref",
                table: "test_provider_ops",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "record",
                table: "test_provider_ops",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "split",
                table: "test_provider_ops",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "limit_from",
                table: "subscription_items",
                type: "text",
                nullable: false,
                defaultValue: "Typed");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "reconciled_at",
                table: "settings",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "decided_by",
                table: "problems",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "part_quantity",
                table: "problems",
                type: "numeric(12,3)",
                precision: 12,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "part_until",
                table: "problems",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "closes",
                table: "pickup_points",
                type: "time without time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "days_checked",
                table: "pickup_points",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<short>(
                name: "open_days",
                table: "pickup_points",
                type: "smallint",
                nullable: true);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "opens",
                table: "pickup_points",
                type: "time without time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "after_id",
                table: "payments",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "called_at",
                table: "payments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "card_dispute_id",
                table: "payments",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "charge_id",
                table: "payments",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "payout_id",
                table: "payments",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "confirmed_by",
                table: "orders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "disputed",
                table: "orders",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "drop_id",
                table: "orders",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "handover_count",
                table: "orders",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "held_by",
                table: "orders",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "payout_id",
                table: "orders",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "takes_planned_at",
                table: "groups",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "charge_id",
                table: "checkouts",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "new_supplier_limit",
                table: "categories",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 300m);

            migrationBuilder.AddColumn<int>(
                name: "price_row_id",
                table: "bids",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "card_disputes",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    order_id = table.Column<int>(type: "integer", nullable: false),
                    supplier_id = table.Column<int>(type: "integer", nullable: false),
                    household_id = table.Column<int>(type: "integer", nullable: false),
                    provider_ref = table.Column<string>(type: "text", nullable: false),
                    asked = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    commission = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    share = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    after_payout = table.Column<bool>(type: "boolean", nullable: false),
                    state = table.Column<string>(type: "text", nullable: false),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    counts_household = table.Column<bool>(type: "boolean", nullable: false),
                    counts_missed = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_card_disputes", x => x.id);
                    table.ForeignKey(
                        name: "fk_card_disputes_households_household_id",
                        column: x => x.household_id,
                        principalTable: "households",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_card_disputes_orders_order_id",
                        column: x => x.order_id,
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_card_disputes_suppliers_supplier_id",
                        column: x => x.supplier_id,
                        principalTable: "suppliers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "drops",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    household_id = table.Column<int>(type: "integer", nullable: false),
                    supplier_id = table.Column<int>(type: "integer", nullable: false),
                    delivery_day = table.Column<DateOnly>(type: "date", nullable: false),
                    way = table.Column<string>(type: "text", nullable: false),
                    door_from = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    door_to = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    pickup_point_id = table.Column<int>(type: "integer", nullable: true),
                    code = table.Column<string>(type: "char(6)", nullable: false),
                    wrong_codes = table.Column<int>(type: "integer", nullable: false),
                    used_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    next_drop_id = table.Column<int>(type: "integer", nullable: true),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    told_day_before = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_drops", x => x.id);
                    table.ForeignKey(
                        name: "fk_drops_drops_next_drop_id",
                        column: x => x.next_drop_id,
                        principalTable: "drops",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_drops_households_household_id",
                        column: x => x.household_id,
                        principalTable: "households",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_drops_pickup_points_pickup_point_id",
                        column: x => x.pickup_point_id,
                        principalTable: "pickup_points",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_drops_suppliers_supplier_id",
                        column: x => x.supplier_id,
                        principalTable: "suppliers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "payouts",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    supplier_id = table.Column<int>(type: "integer", nullable: false),
                    day = table.Column<DateOnly>(type: "date", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    orders = table.Column<int>(type: "integer", nullable: false),
                    supplier_amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    ertad_amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    returns_amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    covered = table.Column<string>(type: "jsonb", nullable: false),
                    given_back = table.Column<string>(type: "jsonb", nullable: false),
                    done_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_payouts", x => x.id);
                    table.ForeignKey(
                        name: "fk_payouts_suppliers_supplier_id",
                        column: x => x.supplier_id,
                        principalTable: "suppliers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "price_rows",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    supplier_id = table.Column<int>(type: "integer", nullable: false),
                    product_id = table.Column<int>(type: "integer", nullable: false),
                    area_ids = table.Column<List<int>>(type: "integer[]", nullable: false),
                    limit_price = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    door = table.Column<bool>(type: "boolean", nullable: false),
                    pickup_point_id = table.Column<int>(type: "integer", nullable: true),
                    day_offset = table.Column<short>(type: "smallint", nullable: false),
                    minimum = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: true),
                    on = table.Column<bool>(type: "boolean", nullable: false),
                    saved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    note = table.Column<string>(type: "text", nullable: true),
                    note_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_price_rows", x => x.id);
                    table.CheckConstraint("ck_price_rows_day_offset", "day_offset between 0 and 2");
                    table.CheckConstraint("ck_price_rows_limit", "limit_price > 0");
                    table.CheckConstraint("ck_price_rows_way", "door or pickup_point_id is not null");
                    table.ForeignKey(
                        name: "fk_price_rows_pickup_points_pickup_point_id",
                        column: x => x.pickup_point_id,
                        principalTable: "pickup_points",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_price_rows_products_product_id",
                        column: x => x.product_id,
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_price_rows_suppliers_supplier_id",
                        column: x => x.supplier_id,
                        principalTable: "suppliers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "reconcile_mismatches",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    key = table.Column<string>(type: "text", nullable: false),
                    provider_ref = table.Column<string>(type: "text", nullable: true),
                    text = table.Column<string>(type: "text", nullable: false),
                    done_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reconcile_mismatches", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "supplier_charges",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    supplier_id = table.Column<int>(type: "integer", nullable: false),
                    kind = table.Column<string>(type: "text", nullable: false),
                    supplier_order_id = table.Column<int>(type: "integer", nullable: true),
                    card_dispute_id = table.Column<int>(type: "integer", nullable: true),
                    amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    covered = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    ended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_supplier_charges", x => x.id);
                    table.ForeignKey(
                        name: "fk_supplier_charges_card_disputes_card_dispute_id",
                        column: x => x.card_dispute_id,
                        principalTable: "card_disputes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_supplier_charges_supplier_orders_supplier_order_id",
                        column: x => x.supplier_order_id,
                        principalTable: "supplier_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_supplier_charges_suppliers_supplier_id",
                        column: x => x.supplier_id,
                        principalTable: "suppliers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            // TECHNICAL.md 0: copy the old data before the old columns go.
            migrationBuilder.Sql(""""
UPDATE wishes SET limit_from = CASE WHEN from_shop_price THEN 'ShopPrice' ELSE 'Typed' END;
UPDATE subscription_items SET limit_from = CASE WHEN from_shop_price THEN 'ShopPrice' ELSE 'Typed' END;
ALTER TABLE drops ADD from_order_id int;
INSERT INTO drops (household_id, supplier_id, delivery_day, way, door_from, door_to, pickup_point_id, code, wrong_codes, told_day_before, closed_at, created_at, from_order_id)
  SELECT o.household_id, so.supplier_id, coalesce(o.delivery_day, g.day), o.way, o.door_from, o.door_to, o.pickup_point_id, o.code, o.wrong_codes, o.told_day_before,
         CASE WHEN o.state IN ('Ordered','ReadyForPickup','HandedOver','NobodyHome') THEN NULL ELSE now() END, now(), o.id
  FROM orders o JOIN supplier_orders so ON so.id = o.supplier_order_id JOIN groups g ON g.id = o.group_id WHERE o.code IS NOT NULL;
UPDATE orders o SET drop_id = d.id FROM drops d WHERE d.from_order_id = o.id;
ALTER TABLE drops DROP from_order_id;
UPDATE orders o SET held_by = so.supplier_id FROM supplier_orders so WHERE so.id = o.supplier_order_id AND o.taken_at IS NOT NULL;
UPDATE test_provider_ops t SET account_ref = s.payout_ref FROM orders o JOIN suppliers s ON s.id = o.held_by WHERE t.ref = o.take_ref AND t.kind = 'Take';
UPDATE orders o SET state = CASE WHEN o.state = 'Confirmed' THEN 'PaidOut' ELSE o.state END, paid_out_at = now(), ended_at = coalesce(o.ended_at, now()),
         plus_return = CASE WHEN EXISTS (SELECT 1 FROM payments p WHERE p.state = 'Succeeded' AND (p.key = 'plusReturn:' || o.id OR p.key LIKE 'plusReturn:' || o.id || '#%')) THEN o.plus_return ELSE 0 END
  WHERE o.paid_out_at IS NULL AND EXISTS (SELECT 1 FROM payments p WHERE p.state = 'Succeeded' AND (p.key = 'payout:' || o.id OR p.key LIKE 'payout:' || o.id || '#%'));
UPDATE orders SET commission = NULL, payout = NULL, plus_return = NULL WHERE paid_out_at IS NULL;
UPDATE payments SET next_try_at = NULL WHERE kind IN ('Payout','PlusReturn') AND state = 'Failed';
UPDATE orders SET confirmed_by = CASE WHEN handed_over_at IS NULL THEN 'Code' ELSE 'GotIt' END WHERE confirmed_at IS NOT NULL;
UPDATE categories SET new_supplier_limit = CASE WHEN key = 'HomeElectronics' THEN 3000 ELSE 300 END;
UPDATE settings SET rules = (rules - 'decideDays') || '{"decideDays":3,"bidFloorPercent":50,"confirmBelowPercent":20,"newSupplierDeliveries":3,"freeExtraWinFee":3.00,"claimHalfFrom":2,"claimRefuseFrom":3,"supplierLostHouseholds":3,"partAnswerHours":24}';
UPDATE groups SET rules = rules || '{"freeExtraWinFee":3.00,"bidFloorPercent":50,"confirmBelowPercent":20}' WHERE rules IS NOT NULL;
"""");

            migrationBuilder.DropColumn(
                name: "from_shop_price",
                table: "wishes");

            migrationBuilder.DropColumn(
                name: "from_shop_price",
                table: "subscription_items");

            migrationBuilder.DropColumn(
                name: "code",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "wrong_codes",
                table: "orders");

            migrationBuilder.AddCheckConstraint(
                name: "ck_wishes_limit_from",
                table: "wishes",
                sql: "limit_from = 'Typed' or auto_buy");

            migrationBuilder.CreateIndex(
                name: "ix_suppliers_payout_ref",
                table: "suppliers",
                column: "payout_ref",
                unique: true,
                filter: "payout_ref is not null");

            migrationBuilder.AddCheckConstraint(
                name: "ck_subscription_items_limit_from",
                table: "subscription_items",
                sql: "limit_from = 'Typed' or auto_buy");

            migrationBuilder.CreateIndex(
                name: "ix_problems_household_id_decided_at",
                table: "problems",
                columns: new[] { "household_id", "decided_at" });

            migrationBuilder.CreateIndex(
                name: "ix_problems_state_part_until",
                table: "problems",
                columns: new[] { "state", "part_until" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_problems_part",
                table: "problems",
                sql: "part_quantity is null or (part_quantity > 0 and part_quantity < quantity)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_pickup_points_hours",
                table: "pickup_points",
                sql: "opens is null or closes is null or opens < closes");

            migrationBuilder.AddCheckConstraint(
                name: "ck_pickup_points_open_days",
                table: "pickup_points",
                sql: "open_days is null or open_days between 1 and 127");

            migrationBuilder.CreateIndex(
                name: "ix_payments_after_id",
                table: "payments",
                column: "after_id");

            migrationBuilder.CreateIndex(
                name: "ix_payments_card_dispute_id",
                table: "payments",
                column: "card_dispute_id");

            migrationBuilder.CreateIndex(
                name: "ix_payments_charge_id",
                table: "payments",
                column: "charge_id");

            migrationBuilder.CreateIndex(
                name: "ix_payments_payout_id",
                table: "payments",
                column: "payout_id");

            migrationBuilder.CreateIndex(
                name: "ix_payments_state_next_try_at",
                table: "payments",
                columns: new[] { "state", "next_try_at" });

            migrationBuilder.CreateIndex(
                name: "ix_orders_drop_id",
                table: "orders",
                column: "drop_id");

            migrationBuilder.CreateIndex(
                name: "ix_orders_held_by",
                table: "orders",
                column: "held_by");

            migrationBuilder.CreateIndex(
                name: "ix_orders_payout_id",
                table: "orders",
                column: "payout_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_orders_disputed",
                table: "orders",
                sql: "disputed >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_orders_refunded",
                table: "orders",
                sql: "refunded >= 0 and refunded + disputed <= total");

            migrationBuilder.CreateIndex(
                name: "ix_checkouts_charge_id",
                table: "checkouts",
                column: "charge_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_categories_new_supplier_limit",
                table: "categories",
                sql: "new_supplier_limit > 0");

            migrationBuilder.CreateIndex(
                name: "ix_bids_price_row_id",
                table: "bids",
                column: "price_row_id");

            migrationBuilder.CreateIndex(
                name: "ix_card_disputes_household_id_decided_at",
                table: "card_disputes",
                columns: new[] { "household_id", "decided_at" });

            migrationBuilder.CreateIndex(
                name: "ix_card_disputes_order_id",
                table: "card_disputes",
                column: "order_id",
                unique: true,
                filter: "state = 'Open'");

            migrationBuilder.CreateIndex(
                name: "ix_card_disputes_supplier_id_state",
                table: "card_disputes",
                columns: new[] { "supplier_id", "state" });

            migrationBuilder.CreateIndex(
                name: "ix_drops_code",
                table: "drops",
                column: "code",
                unique: true,
                filter: "closed_at is null");

            migrationBuilder.CreateIndex(
                name: "ix_drops_household_id_delivery_day",
                table: "drops",
                columns: new[] { "household_id", "delivery_day" });

            migrationBuilder.CreateIndex(
                name: "ix_drops_next_drop_id",
                table: "drops",
                column: "next_drop_id");

            migrationBuilder.CreateIndex(
                name: "ix_drops_pickup_point_id",
                table: "drops",
                column: "pickup_point_id");

            migrationBuilder.CreateIndex(
                name: "ix_drops_supplier_id_delivery_day",
                table: "drops",
                columns: new[] { "supplier_id", "delivery_day" });

            migrationBuilder.CreateIndex(
                name: "ix_payouts_supplier_id_day",
                table: "payouts",
                columns: new[] { "supplier_id", "day" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_price_rows_pickup_point_id",
                table: "price_rows",
                column: "pickup_point_id");

            migrationBuilder.CreateIndex(
                name: "ix_price_rows_product_id",
                table: "price_rows",
                column: "product_id",
                filter: "\"on\"");

            migrationBuilder.CreateIndex(
                name: "ix_price_rows_supplier_id",
                table: "price_rows",
                column: "supplier_id");

            migrationBuilder.CreateIndex(
                name: "ix_reconcile_mismatches_key",
                table: "reconcile_mismatches",
                column: "key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_supplier_charges_card_dispute_id",
                table: "supplier_charges",
                column: "card_dispute_id");

            migrationBuilder.CreateIndex(
                name: "ix_supplier_charges_supplier_id_ended_at",
                table: "supplier_charges",
                columns: new[] { "supplier_id", "ended_at" });

            migrationBuilder.CreateIndex(
                name: "ix_supplier_charges_supplier_order_id",
                table: "supplier_charges",
                column: "supplier_order_id",
                unique: true,
                filter: "kind = 'ExtraWinFee'");

            migrationBuilder.AddForeignKey(
                name: "fk_bids_price_rows_price_row_id",
                table: "bids",
                column: "price_row_id",
                principalTable: "price_rows",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "fk_checkouts_supplier_charges_charge_id",
                table: "checkouts",
                column: "charge_id",
                principalTable: "supplier_charges",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_orders_drops_drop_id",
                table: "orders",
                column: "drop_id",
                principalTable: "drops",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_orders_payouts_payout_id",
                table: "orders",
                column: "payout_id",
                principalTable: "payouts",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_orders_suppliers_held_by",
                table: "orders",
                column: "held_by",
                principalTable: "suppliers",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_payments_card_disputes_card_dispute_id",
                table: "payments",
                column: "card_dispute_id",
                principalTable: "card_disputes",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_payments_payments_after_id",
                table: "payments",
                column: "after_id",
                principalTable: "payments",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_payments_payouts_payout_id",
                table: "payments",
                column: "payout_id",
                principalTable: "payouts",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_payments_supplier_charges_charge_id",
                table: "payments",
                column: "charge_id",
                principalTable: "supplier_charges",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_bids_price_rows_price_row_id",
                table: "bids");

            migrationBuilder.DropForeignKey(
                name: "fk_checkouts_supplier_charges_charge_id",
                table: "checkouts");

            migrationBuilder.DropForeignKey(
                name: "fk_orders_drops_drop_id",
                table: "orders");

            migrationBuilder.DropForeignKey(
                name: "fk_orders_payouts_payout_id",
                table: "orders");

            migrationBuilder.DropForeignKey(
                name: "fk_orders_suppliers_held_by",
                table: "orders");

            migrationBuilder.DropForeignKey(
                name: "fk_payments_card_disputes_card_dispute_id",
                table: "payments");

            migrationBuilder.DropForeignKey(
                name: "fk_payments_payments_after_id",
                table: "payments");

            migrationBuilder.DropForeignKey(
                name: "fk_payments_payouts_payout_id",
                table: "payments");

            migrationBuilder.DropForeignKey(
                name: "fk_payments_supplier_charges_charge_id",
                table: "payments");

            migrationBuilder.DropTable(
                name: "drops");

            migrationBuilder.DropTable(
                name: "payouts");

            migrationBuilder.DropTable(
                name: "price_rows");

            migrationBuilder.DropTable(
                name: "reconcile_mismatches");

            migrationBuilder.DropTable(
                name: "supplier_charges");

            migrationBuilder.DropTable(
                name: "card_disputes");

            migrationBuilder.DropCheckConstraint(
                name: "ck_wishes_limit_from",
                table: "wishes");

            migrationBuilder.DropIndex(
                name: "ix_suppliers_payout_ref",
                table: "suppliers");

            migrationBuilder.DropCheckConstraint(
                name: "ck_subscription_items_limit_from",
                table: "subscription_items");

            migrationBuilder.DropIndex(
                name: "ix_problems_household_id_decided_at",
                table: "problems");

            migrationBuilder.DropIndex(
                name: "ix_problems_state_part_until",
                table: "problems");

            migrationBuilder.DropCheckConstraint(
                name: "ck_problems_part",
                table: "problems");

            migrationBuilder.DropCheckConstraint(
                name: "ck_pickup_points_hours",
                table: "pickup_points");

            migrationBuilder.DropCheckConstraint(
                name: "ck_pickup_points_open_days",
                table: "pickup_points");

            migrationBuilder.DropIndex(
                name: "ix_payments_after_id",
                table: "payments");

            migrationBuilder.DropIndex(
                name: "ix_payments_card_dispute_id",
                table: "payments");

            migrationBuilder.DropIndex(
                name: "ix_payments_charge_id",
                table: "payments");

            migrationBuilder.DropIndex(
                name: "ix_payments_payout_id",
                table: "payments");

            migrationBuilder.DropIndex(
                name: "ix_payments_state_next_try_at",
                table: "payments");

            migrationBuilder.DropIndex(
                name: "ix_orders_drop_id",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_orders_held_by",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_orders_payout_id",
                table: "orders");

            migrationBuilder.DropCheckConstraint(
                name: "ck_orders_disputed",
                table: "orders");

            migrationBuilder.DropCheckConstraint(
                name: "ck_orders_refunded",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_checkouts_charge_id",
                table: "checkouts");

            migrationBuilder.DropCheckConstraint(
                name: "ck_categories_new_supplier_limit",
                table: "categories");

            migrationBuilder.DropIndex(
                name: "ix_bids_price_row_id",
                table: "bids");

            migrationBuilder.DropColumn(
                name: "limit_from",
                table: "wishes");

            migrationBuilder.DropColumn(
                name: "recovery_at",
                table: "users");

            migrationBuilder.DropColumn(
                name: "recovery_hash",
                table: "users");

            migrationBuilder.DropColumn(
                name: "account_ref",
                table: "test_provider_ops");

            migrationBuilder.DropColumn(
                name: "record",
                table: "test_provider_ops");

            migrationBuilder.DropColumn(
                name: "split",
                table: "test_provider_ops");

            migrationBuilder.DropColumn(
                name: "limit_from",
                table: "subscription_items");

            migrationBuilder.DropColumn(
                name: "reconciled_at",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "decided_by",
                table: "problems");

            migrationBuilder.DropColumn(
                name: "part_quantity",
                table: "problems");

            migrationBuilder.DropColumn(
                name: "part_until",
                table: "problems");

            migrationBuilder.DropColumn(
                name: "closes",
                table: "pickup_points");

            migrationBuilder.DropColumn(
                name: "days_checked",
                table: "pickup_points");

            migrationBuilder.DropColumn(
                name: "open_days",
                table: "pickup_points");

            migrationBuilder.DropColumn(
                name: "opens",
                table: "pickup_points");

            migrationBuilder.DropColumn(
                name: "after_id",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "called_at",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "card_dispute_id",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "charge_id",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "payout_id",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "confirmed_by",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "disputed",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "drop_id",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "handover_count",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "held_by",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "payout_id",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "takes_planned_at",
                table: "groups");

            migrationBuilder.DropColumn(
                name: "charge_id",
                table: "checkouts");

            migrationBuilder.DropColumn(
                name: "new_supplier_limit",
                table: "categories");

            migrationBuilder.DropColumn(
                name: "price_row_id",
                table: "bids");

            migrationBuilder.AddColumn<bool>(
                name: "from_shop_price",
                table: "wishes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "from_shop_price",
                table: "subscription_items",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "code",
                table: "orders",
                type: "char(6)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "wrong_codes",
                table: "orders",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddCheckConstraint(
                name: "ck_wishes_from_shop_price",
                table: "wishes",
                sql: "not from_shop_price or auto_buy");

            migrationBuilder.AddCheckConstraint(
                name: "ck_subscription_items_from_shop_price",
                table: "subscription_items",
                sql: "not from_shop_price or auto_buy");

            migrationBuilder.CreateIndex(
                name: "ix_problems_household_id",
                table: "problems",
                column: "household_id");

            migrationBuilder.CreateIndex(
                name: "ix_orders_code",
                table: "orders",
                column: "code",
                unique: true,
                filter: "state in ('Ordered', 'ReadyForPickup', 'HandedOver', 'NobodyHome')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_orders_refunded",
                table: "orders",
                sql: "refunded >= 0 and refunded <= total");
        }
    }
}
