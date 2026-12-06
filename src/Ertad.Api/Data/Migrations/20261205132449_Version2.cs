using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Ertad.Data.Migrations
{
    /// <inheritdoc />
    public partial class Version2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Version 1 data is not carried over (TECHNICAL.md 0): the next start seeds the catalogue and, with demo, the version 2 demo.
            migrationBuilder.Sql("TRUNCATE areas, basket_items, baskets, closed_days, collection_choices, counter_offers, credit_entries, final_offers, groups, history, households, invitations, job_errors, messages, notifications, offer_rounds, offers, order_lines, orders, password_links, problems, products, request_log, requests, settings, shop_prices, subscription_days, subscription_items, subscriptions, supplier_orders, suppliers, users, wish_answers, wishes RESTART IDENTITY CASCADE");

            migrationBuilder.DropForeignKey(
                name: "fk_groups_offers_chosen_offer_id",
                table: "groups");

            migrationBuilder.DropForeignKey(
                name: "fk_history_suppliers_actor_supplier_id",
                table: "history");

            migrationBuilder.DropForeignKey(
                name: "fk_households_households_credit_to_id",
                table: "households");

            migrationBuilder.DropForeignKey(
                name: "fk_messages_groups_group_id",
                table: "messages");

            migrationBuilder.DropForeignKey(
                name: "fk_messages_requests_request_id",
                table: "messages");

            migrationBuilder.DropForeignKey(
                name: "fk_messages_users_passed_on_by",
                table: "messages");

            migrationBuilder.DropForeignKey(
                name: "fk_orders_areas_area_id",
                table: "orders");

            migrationBuilder.DropForeignKey(
                name: "fk_problems_order_lines_line_id",
                table: "problems");

            migrationBuilder.DropForeignKey(
                name: "fk_problems_users_answered_by",
                table: "problems");

            migrationBuilder.DropForeignKey(
                name: "fk_supplier_orders_offers_offer_id",
                table: "supplier_orders");

            migrationBuilder.DropTable(
                name: "closed_days");

            migrationBuilder.DropTable(
                name: "collection_choices");

            migrationBuilder.DropTable(
                name: "counter_offers");

            migrationBuilder.DropTable(
                name: "credit_entries");

            migrationBuilder.DropTable(
                name: "offer_rounds");

            migrationBuilder.DropTable(
                name: "order_lines");

            migrationBuilder.DropTable(
                name: "wish_answers");

            migrationBuilder.DropTable(
                name: "offers");

            migrationBuilder.DropTable(
                name: "final_offers");

            migrationBuilder.DropTable(
                name: "requests");

            migrationBuilder.DropCheckConstraint(
                name: "ck_wishes_group",
                table: "wishes");

            migrationBuilder.DropIndex(
                name: "ix_supplier_orders_group_id",
                table: "supplier_orders");

            migrationBuilder.DropIndex(
                name: "ix_supplier_orders_state_day",
                table: "supplier_orders");

            migrationBuilder.DropIndex(
                name: "ix_supplier_orders_supplier_id_ended_at",
                table: "supplier_orders");

            migrationBuilder.DropCheckConstraint(
                name: "ck_settings_fee",
                table: "settings");

            migrationBuilder.DropIndex(
                name: "ix_problems_answered_by",
                table: "problems");

            migrationBuilder.DropIndex(
                name: "ix_problems_state",
                table: "problems");

            migrationBuilder.DropCheckConstraint(
                name: "ck_problems_amount",
                table: "problems");

            migrationBuilder.DropIndex(
                name: "ix_orders_area_id_day",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_orders_code",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_orders_household_id_area_id_day",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_orders_household_id_day",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_messages_group_id",
                table: "messages");

            migrationBuilder.DropIndex(
                name: "ix_messages_passed_on_by",
                table: "messages");

            migrationBuilder.DropIndex(
                name: "ix_messages_request_id",
                table: "messages");

            migrationBuilder.DropIndex(
                name: "ix_households_credit_to_id",
                table: "households");

            migrationBuilder.DropIndex(
                name: "ix_history_actor_supplier_id",
                table: "history");

            migrationBuilder.DropIndex(
                name: "ix_groups_area_id_state",
                table: "groups");

            migrationBuilder.DropIndex(
                name: "ix_groups_product_id_area_id_day",
                table: "groups");

            migrationBuilder.DropIndex(
                name: "ix_groups_state_closes_at",
                table: "groups");

            migrationBuilder.DropColumn(
                name: "agreed_day",
                table: "supplier_orders");

            migrationBuilder.DropColumn(
                name: "arrival_time",
                table: "supplier_orders");

            migrationBuilder.DropColumn(
                name: "arrived_at",
                table: "supplier_orders");

            migrationBuilder.DropColumn(
                name: "arrived_quantity",
                table: "supplier_orders");

            migrationBuilder.DropColumn(
                name: "confirm_until",
                table: "supplier_orders");

            migrationBuilder.DropColumn(
                name: "confirmed_at",
                table: "supplier_orders");

            migrationBuilder.DropColumn(
                name: "day",
                table: "supplier_orders");

            migrationBuilder.DropColumn(
                name: "delivery_cost",
                table: "supplier_orders");

            migrationBuilder.DropColumn(
                name: "issue_day",
                table: "supplier_orders");

            migrationBuilder.DropColumn(
                name: "issue_reason",
                table: "supplier_orders");

            migrationBuilder.DropColumn(
                name: "ordered_quantity",
                table: "supplier_orders");

            migrationBuilder.DropColumn(
                name: "paid_amount",
                table: "supplier_orders");

            migrationBuilder.DropColumn(
                name: "paid_on",
                table: "supplier_orders");

            migrationBuilder.DropColumn(
                name: "fee",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "home_fee",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "answered_by",
                table: "problems");

            migrationBuilder.DropColumn(
                name: "credit_used",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "day",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "home_charged",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "kind",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "pickup_address",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "slot",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "group_id",
                table: "messages");

            migrationBuilder.DropColumn(
                name: "kind",
                table: "messages");

            migrationBuilder.DropColumn(
                name: "passed_on_at",
                table: "messages");

            migrationBuilder.DropColumn(
                name: "request_id",
                table: "messages");

            migrationBuilder.DropColumn(
                name: "blocked_at",
                table: "households");

            migrationBuilder.DropColumn(
                name: "credit_to_id",
                table: "households");

            migrationBuilder.DropColumn(
                name: "preferred_slot",
                table: "households");

            migrationBuilder.DropColumn(
                name: "fee",
                table: "groups");

            migrationBuilder.DropColumn(
                name: "version",
                table: "groups");

            migrationBuilder.DropColumn(
                name: "home_from",
                table: "areas");

            migrationBuilder.DropColumn(
                name: "home_to",
                table: "areas");

            migrationBuilder.DropColumn(
                name: "pickup_address",
                table: "areas");

            migrationBuilder.DropColumn(
                name: "pickup_name",
                table: "areas");

            migrationBuilder.DropColumn(
                name: "slots",
                table: "areas");

            migrationBuilder.RenameColumn(
                name: "note",
                table: "suppliers",
                newName: "warned_for");

            migrationBuilder.RenameColumn(
                name: "email",
                table: "suppliers",
                newName: "suspended_reason");

            migrationBuilder.RenameColumn(
                name: "active",
                table: "suppliers",
                newName: "suspended_by_admin");

            migrationBuilder.RenameColumn(
                name: "refuse_until_collected",
                table: "supplier_orders",
                newName: "told_day_before");

            migrationBuilder.RenameColumn(
                name: "refuse_until",
                table: "supplier_orders",
                newName: "delivering_at");

            migrationBuilder.RenameColumn(
                name: "reduced_at",
                table: "supplier_orders",
                newName: "cancelled_at");

            migrationBuilder.RenameColumn(
                name: "offer_id",
                table: "supplier_orders",
                newName: "bid_id");

            migrationBuilder.RenameColumn(
                name: "moved_at",
                table: "supplier_orders",
                newName: "accepted_at");

            migrationBuilder.RenameColumn(
                name: "move_reason",
                table: "supplier_orders",
                newName: "cancel_reason");

            migrationBuilder.RenameColumn(
                name: "issue_at",
                table: "supplier_orders",
                newName: "accept_until");

            migrationBuilder.RenameColumn(
                name: "goods_price",
                table: "supplier_orders",
                newName: "price");

            migrationBuilder.RenameIndex(
                name: "ix_supplier_orders_offer_id",
                table: "supplier_orders",
                newName: "ix_supplier_orders_bid_id");

            migrationBuilder.RenameColumn(
                name: "line_id",
                table: "problems",
                newName: "order_id");

            migrationBuilder.RenameColumn(
                name: "answer",
                table: "problems",
                newName: "supplier_reason");

            migrationBuilder.RenameColumn(
                name: "amount",
                table: "problems",
                newName: "quantity");

            migrationBuilder.RenameColumn(
                name: "accepted_amount",
                table: "problems",
                newName: "decided_quantity");

            migrationBuilder.RenameIndex(
                name: "ix_problems_line_id",
                table: "problems",
                newName: "ix_problems_order_id");

            migrationBuilder.RenameColumn(
                name: "told_not_ready",
                table: "orders",
                newName: "plus");

            migrationBuilder.RenameColumn(
                name: "pickup_name",
                table: "orders",
                newName: "way");

            migrationBuilder.RenameColumn(
                name: "packed_at",
                table: "orders",
                newName: "taken_at");

            migrationBuilder.RenameColumn(
                name: "lines_total",
                table: "orders",
                newName: "refunded");

            migrationBuilder.RenameColumn(
                name: "home_free",
                table: "orders",
                newName: "late");

            migrationBuilder.RenameColumn(
                name: "home_fee",
                table: "orders",
                newName: "price");

            migrationBuilder.RenameColumn(
                name: "collected_at",
                table: "orders",
                newName: "report_until");

            migrationBuilder.RenameColumn(
                name: "collect_by",
                table: "orders",
                newName: "ready_at");

            migrationBuilder.RenameColumn(
                name: "area_id",
                table: "orders",
                newName: "wrong_codes");

            migrationBuilder.RenameColumn(
                name: "passed_on_by",
                table: "messages",
                newName: "notification_id");

            migrationBuilder.RenameColumn(
                name: "not_collected_from",
                table: "households",
                newName: "card_saved_at");

            migrationBuilder.RenameColumn(
                name: "actor_supplier_id",
                table: "history",
                newName: "supplier_id");

            migrationBuilder.RenameColumn(
                name: "stop_text",
                table: "groups",
                newName: "waiting_for");

            migrationBuilder.RenameColumn(
                name: "final_price",
                table: "groups",
                newName: "shop_price");

            migrationBuilder.RenameColumn(
                name: "deciding_reason",
                table: "groups",
                newName: "shop_source");

            migrationBuilder.RenameColumn(
                name: "decide_until",
                table: "groups",
                newName: "reminded_at");

            migrationBuilder.RenameColumn(
                name: "chosen_offer_id",
                table: "groups",
                newName: "winning_bid_id");

            migrationBuilder.RenameColumn(
                name: "arrived_at",
                table: "groups",
                newName: "ends_at");

            migrationBuilder.RenameIndex(
                name: "ix_groups_chosen_offer_id",
                table: "groups",
                newName: "ix_groups_winning_bid_id");

            migrationBuilder.CreateSequence(
                name: "bid_seq");

            migrationBuilder.AddColumn<string>(
                name: "asked_reason",
                table: "wishes",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "keep_wish",
                table: "wishes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "stop_told_for",
                table: "wishes",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "way",
                table: "wishes",
                type: "text",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "phone",
                table: "suppliers",
                type: "text",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "card_ref",
                table: "suppliers",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "card_saved_at",
                table: "suppliers",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "company_code",
                table: "suppliers",
                type: "char(9)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "counting_from",
                table: "suppliers",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<bool>(
                name: "demo_accepts",
                table: "suppliers",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<List<int>>(
                name: "door_area_ids",
                table: "suppliers",
                type: "integer[]",
                nullable: false);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "door_from",
                table: "suppliers",
                type: "time without time zone",
                nullable: true);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "door_to",
                table: "suppliers",
                type: "time without time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "payout_ref",
                table: "suppliers",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "state",
                table: "suppliers",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "suspended_until",
                table: "suppliers",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "terms_at",
                table: "suppliers",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<int>(
                name: "user_id",
                table: "suppliers",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "last_tick_at",
                table: "settings",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "rules",
                table: "settings",
                type: "jsonb",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "admin_reason",
                table: "problems",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "answer_until",
                table: "problems",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "decide_until",
                table: "problems",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "decided_at",
                table: "problems",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "refund",
                table: "problems",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "code",
                table: "orders",
                type: "char(6)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AddColumn<decimal>(
                name: "amount",
                table: "orders",
                type: "numeric(12,3)",
                precision: 12,
                scale: 3,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "cancel_until",
                table: "orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "commission",
                table: "orders",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "confirmed_at",
                table: "orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "delivered",
                table: "orders",
                type: "numeric(12,3)",
                precision: 12,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "delivery_day",
                table: "orders",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "door_from",
                table: "orders",
                type: "time without time zone",
                nullable: true);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "door_to",
                table: "orders",
                type: "time without time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "group_id",
                table: "orders",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "handed_over_at",
                table: "orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "hold_number",
                table: "orders",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "hold_ref",
                table: "orders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "not_collected_at",
                table: "orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "paid_out_at",
                table: "orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "payout",
                table: "orders",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "pickup_point_id",
                table: "orders",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "plus_return",
                table: "orders",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "rated_at",
                table: "orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "rating_text",
                table: "orders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "refunded_quantity",
                table: "orders",
                type: "numeric(12,3)",
                precision: 12,
                scale: 3,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateOnly>(
                name: "second_try_day",
                table: "orders",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "stars",
                table: "orders",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "supplier_order_id",
                table: "orders",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "take_ref",
                table: "orders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "wish_id",
                table: "orders",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AlterColumn<int>(
                name: "household_id",
                table: "notifications",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AddColumn<string>(
                name: "card_ref",
                table: "households",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "answer_until",
                table: "groups",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ceiling",
                table: "groups",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "commission_percent",
                table: "groups",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<List<int>>(
                name: "eligible",
                table: "groups",
                type: "integer[]",
                nullable: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "opens_at",
                table: "groups",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<decimal>(
                name: "price",
                table: "groups",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "quantity_at_end",
                table: "groups",
                type: "numeric(12,3)",
                precision: 12,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "rules",
                table: "groups",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "shop_seen_on",
                table: "groups",
                type: "date",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "categories",
                columns: table => new
                {
                    key = table.Column<string>(type: "text", nullable: false),
                    commission_percent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_categories", x => x.key);
                    table.CheckConstraint("ck_categories_commission", "commission_percent between 0 and 20");
                });

            migrationBuilder.CreateTable(
                name: "checkouts",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    purpose = table.Column<string>(type: "text", nullable: false),
                    user_id = table.Column<int>(type: "integer", nullable: false),
                    household_id = table.Column<int>(type: "integer", nullable: true),
                    supplier_id = table.Column<int>(type: "integer", nullable: true),
                    items = table.Column<string>(type: "jsonb", nullable: true),
                    amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    state = table.Column<string>(type: "text", nullable: false),
                    return_path = table.Column<string>(type: "text", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    done_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_checkouts", x => x.id);
                    table.ForeignKey(
                        name: "fk_checkouts_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "demo_bids",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    group_id = table.Column<int>(type: "integer", nullable: false),
                    supplier_id = table.Column<int>(type: "integer", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    price = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    steps = table.Column<string>(type: "jsonb", nullable: false),
                    minimum = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: true),
                    delivery_day = table.Column<DateOnly>(type: "date", nullable: false),
                    door = table.Column<bool>(type: "boolean", nullable: false),
                    pickup_point_id = table.Column<int>(type: "integer", nullable: true),
                    done_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_demo_bids", x => x.id);
                    table.ForeignKey(
                        name: "fk_demo_bids_groups_group_id",
                        column: x => x.group_id,
                        principalTable: "groups",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_demo_bids_suppliers_supplier_id",
                        column: x => x.supplier_id,
                        principalTable: "suppliers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "password_requests",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    email = table.Column<string>(type: "text", nullable: false),
                    done_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_password_requests", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "periods",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    kind = table.Column<string>(type: "text", nullable: false),
                    supplier_id = table.Column<int>(type: "integer", nullable: true),
                    household_id = table.Column<int>(type: "integer", nullable: true),
                    starts_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ends_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    fee = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    renew = table.Column<bool>(type: "boolean", nullable: false),
                    state = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_periods", x => x.id);
                    table.CheckConstraint("ck_periods_owner", "(supplier_id is null) <> (household_id is null)");
                    table.ForeignKey(
                        name: "fk_periods_households_household_id",
                        column: x => x.household_id,
                        principalTable: "households",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_periods_suppliers_supplier_id",
                        column: x => x.supplier_id,
                        principalTable: "suppliers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "pickup_points",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    supplier_id = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    address = table.Column<string>(type: "text", nullable: false),
                    hours = table.Column<string>(type: "text", nullable: false),
                    active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pickup_points", x => x.id);
                    table.ForeignKey(
                        name: "fk_pickup_points_suppliers_supplier_id",
                        column: x => x.supplier_id,
                        principalTable: "suppliers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "record_events",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    supplier_id = table.Column<int>(type: "integer", nullable: false),
                    supplier_order_id = table.Column<int>(type: "integer", nullable: false),
                    kind = table.Column<string>(type: "text", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_record_events", x => x.id);
                    table.ForeignKey(
                        name: "fk_record_events_supplier_orders_supplier_order_id",
                        column: x => x.supplier_order_id,
                        principalTable: "supplier_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_record_events_suppliers_supplier_id",
                        column: x => x.supplier_id,
                        principalTable: "suppliers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "test_provider_methods",
                columns: table => new
                {
                    @ref = table.Column<string>(name: "ref", type: "text", nullable: false),
                    kind = table.Column<string>(type: "text", nullable: false),
                    owner = table.Column<string>(type: "text", nullable: false),
                    removed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_test_provider_methods", x => x.@ref);
                });

            migrationBuilder.CreateTable(
                name: "test_provider_ops",
                columns: table => new
                {
                    key = table.Column<string>(type: "text", nullable: false),
                    kind = table.Column<string>(type: "text", nullable: false),
                    method_ref = table.Column<string>(type: "text", nullable: true),
                    parent_ref = table.Column<string>(type: "text", nullable: true),
                    amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    @ref = table.Column<string>(name: "ref", type: "text", nullable: false),
                    ok = table.Column<bool>(type: "boolean", nullable: false),
                    error = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_test_provider_ops", x => x.key);
                });

            migrationBuilder.CreateTable(
                name: "payments",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    key = table.Column<string>(type: "text", nullable: false),
                    kind = table.Column<string>(type: "text", nullable: false),
                    state = table.Column<string>(type: "text", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    order_id = table.Column<int>(type: "integer", nullable: true),
                    supplier_id = table.Column<int>(type: "integer", nullable: true),
                    household_id = table.Column<int>(type: "integer", nullable: true),
                    period_id = table.Column<int>(type: "integer", nullable: true),
                    problem_id = table.Column<int>(type: "integer", nullable: true),
                    reason = table.Column<string>(type: "text", nullable: true),
                    quantity = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: true),
                    provider_ref = table.Column<string>(type: "text", nullable: true),
                    error = table.Column<string>(type: "text", nullable: true),
                    retry_of = table.Column<int>(type: "integer", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_payments", x => x.id);
                    table.ForeignKey(
                        name: "fk_payments_households_household_id",
                        column: x => x.household_id,
                        principalTable: "households",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_payments_orders_order_id",
                        column: x => x.order_id,
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_payments_payments_retry_of",
                        column: x => x.retry_of,
                        principalTable: "payments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_payments_periods_period_id",
                        column: x => x.period_id,
                        principalTable: "periods",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_payments_problems_problem_id",
                        column: x => x.problem_id,
                        principalTable: "problems",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_payments_suppliers_supplier_id",
                        column: x => x.supplier_id,
                        principalTable: "suppliers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "bids",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    group_id = table.Column<int>(type: "integer", nullable: false),
                    supplier_id = table.Column<int>(type: "integer", nullable: false),
                    state = table.Column<string>(type: "text", nullable: false),
                    price = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    steps = table.Column<string>(type: "jsonb", nullable: false),
                    minimum = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: true),
                    delivery_day = table.Column<DateOnly>(type: "date", nullable: false),
                    door_from = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    door_to = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    pickup_point_id = table.Column<int>(type: "integer", nullable: true),
                    commission_percent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    seq = table.Column<long>(type: "bigint", nullable: false),
                    first_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    placed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    offered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    offer_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    answered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    removed_reason = table.Column<string>(type: "text", nullable: true),
                    outbid_told_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_bids", x => x.id);
                    table.CheckConstraint("ck_bids_price", "price > 0");
                    table.CheckConstraint("ck_bids_way", "door_from is not null or pickup_point_id is not null");
                    table.ForeignKey(
                        name: "fk_bids_groups_group_id",
                        column: x => x.group_id,
                        principalTable: "groups",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_bids_pickup_points_pickup_point_id",
                        column: x => x.pickup_point_id,
                        principalTable: "pickup_points",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_bids_suppliers_supplier_id",
                        column: x => x.supplier_id,
                        principalTable: "suppliers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "bid_versions",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    bid_id = table.Column<int>(type: "integer", nullable: false),
                    price = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    steps = table.Column<string>(type: "jsonb", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_bid_versions", x => x.id);
                    table.ForeignKey(
                        name: "fk_bid_versions_bids_bid_id",
                        column: x => x.bid_id,
                        principalTable: "bids",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "pass_ons",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    supplier_order_id = table.Column<int>(type: "integer", nullable: false),
                    supplier_id = table.Column<int>(type: "integer", nullable: false),
                    bid_id = table.Column<int>(type: "integer", nullable: false),
                    reason = table.Column<string>(type: "text", nullable: false),
                    counts_as_missed = table.Column<bool>(type: "boolean", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pass_ons", x => x.id);
                    table.ForeignKey(
                        name: "fk_pass_ons_bids_bid_id",
                        column: x => x.bid_id,
                        principalTable: "bids",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_pass_ons_supplier_orders_supplier_order_id",
                        column: x => x.supplier_order_id,
                        principalTable: "supplier_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_pass_ons_suppliers_supplier_id",
                        column: x => x.supplier_id,
                        principalTable: "suppliers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_wishes_group",
                table: "wishes",
                sql: "group_id is not null or state not in ('InGroup', 'Asked', 'Yes', 'No', 'Ordered')");

            migrationBuilder.CreateIndex(
                name: "ix_suppliers_company_code",
                table: "suppliers",
                column: "company_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_suppliers_state",
                table: "suppliers",
                column: "state");

            migrationBuilder.CreateIndex(
                name: "ix_suppliers_user_id",
                table: "suppliers",
                column: "user_id",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_suppliers_company_code",
                table: "suppliers",
                sql: "company_code ~ '^[0-9]{9}$'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_suppliers_door",
                table: "suppliers",
                sql: "door_from is null or door_from < door_to");

            migrationBuilder.CreateIndex(
                name: "ix_supplier_orders_group_id",
                table: "supplier_orders",
                column: "group_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_supplier_orders_state_accept_until",
                table: "supplier_orders",
                columns: new[] { "state", "accept_until" });

            migrationBuilder.CreateIndex(
                name: "ix_supplier_orders_supplier_id_state",
                table: "supplier_orders",
                columns: new[] { "supplier_id", "state" });

            migrationBuilder.CreateIndex(
                name: "ix_problems_state_answer_until",
                table: "problems",
                columns: new[] { "state", "answer_until" });

            migrationBuilder.CreateIndex(
                name: "ix_problems_state_decide_until",
                table: "problems",
                columns: new[] { "state", "decide_until" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_problems_quantity",
                table: "problems",
                sql: "quantity > 0");

            migrationBuilder.CreateIndex(
                name: "ix_orders_code",
                table: "orders",
                column: "code",
                unique: true,
                filter: "state in ('Ordered', 'ReadyForPickup', 'HandedOver', 'NobodyHome')");

            migrationBuilder.CreateIndex(
                name: "ix_orders_group_id_state",
                table: "orders",
                columns: new[] { "group_id", "state" });

            migrationBuilder.CreateIndex(
                name: "ix_orders_household_id_state",
                table: "orders",
                columns: new[] { "household_id", "state" });

            migrationBuilder.CreateIndex(
                name: "ix_orders_pickup_point_id",
                table: "orders",
                column: "pickup_point_id");

            migrationBuilder.CreateIndex(
                name: "ix_orders_state_report_until",
                table: "orders",
                columns: new[] { "state", "report_until" });

            migrationBuilder.CreateIndex(
                name: "ix_orders_supplier_order_id_state",
                table: "orders",
                columns: new[] { "supplier_order_id", "state" });

            migrationBuilder.CreateIndex(
                name: "ix_orders_wish_id_group_id",
                table: "orders",
                columns: new[] { "wish_id", "group_id" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_orders_refunded",
                table: "orders",
                sql: "refunded >= 0 and refunded <= total");

            migrationBuilder.AddCheckConstraint(
                name: "ck_orders_stars",
                table: "orders",
                sql: "stars is null or stars between 1 and 5");

            migrationBuilder.CreateIndex(
                name: "ix_history_supplier_id_id",
                table: "history",
                columns: new[] { "supplier_id", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_groups_area_id",
                table: "groups",
                column: "area_id");

            migrationBuilder.CreateIndex(
                name: "ix_groups_product_id_area_id_day",
                table: "groups",
                columns: new[] { "product_id", "area_id", "day" },
                unique: true,
                filter: "state in ('Open', 'Auction')");

            migrationBuilder.CreateIndex(
                name: "ix_groups_state_answer_until",
                table: "groups",
                columns: new[] { "state", "answer_until" });

            migrationBuilder.CreateIndex(
                name: "ix_groups_state_ends_at",
                table: "groups",
                columns: new[] { "state", "ends_at" });

            migrationBuilder.CreateIndex(
                name: "ix_groups_state_opens_at",
                table: "groups",
                columns: new[] { "state", "opens_at" });

            migrationBuilder.CreateIndex(
                name: "ix_bid_versions_bid_id_at",
                table: "bid_versions",
                columns: new[] { "bid_id", "at" });

            migrationBuilder.CreateIndex(
                name: "ix_bids_group_id_state",
                table: "bids",
                columns: new[] { "group_id", "state" });

            migrationBuilder.CreateIndex(
                name: "ix_bids_group_id_supplier_id",
                table: "bids",
                columns: new[] { "group_id", "supplier_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_bids_pickup_point_id",
                table: "bids",
                column: "pickup_point_id");

            migrationBuilder.CreateIndex(
                name: "ix_bids_supplier_id",
                table: "bids",
                column: "supplier_id");

            migrationBuilder.CreateIndex(
                name: "ix_checkouts_state_expires_at",
                table: "checkouts",
                columns: new[] { "state", "expires_at" });

            migrationBuilder.CreateIndex(
                name: "ix_checkouts_user_id",
                table: "checkouts",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_demo_bids_done_at_at",
                table: "demo_bids",
                columns: new[] { "done_at", "at" });

            migrationBuilder.CreateIndex(
                name: "ix_demo_bids_group_id",
                table: "demo_bids",
                column: "group_id");

            migrationBuilder.CreateIndex(
                name: "ix_demo_bids_supplier_id",
                table: "demo_bids",
                column: "supplier_id");

            migrationBuilder.CreateIndex(
                name: "ix_pass_ons_bid_id",
                table: "pass_ons",
                column: "bid_id");

            migrationBuilder.CreateIndex(
                name: "ix_pass_ons_supplier_id",
                table: "pass_ons",
                column: "supplier_id");

            migrationBuilder.CreateIndex(
                name: "ix_pass_ons_supplier_order_id",
                table: "pass_ons",
                column: "supplier_order_id");

            migrationBuilder.CreateIndex(
                name: "ix_password_requests_done_at",
                table: "password_requests",
                column: "done_at");

            migrationBuilder.CreateIndex(
                name: "ix_payments_household_id",
                table: "payments",
                column: "household_id");

            migrationBuilder.CreateIndex(
                name: "ix_payments_key",
                table: "payments",
                column: "key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_payments_order_id",
                table: "payments",
                column: "order_id");

            migrationBuilder.CreateIndex(
                name: "ix_payments_period_id",
                table: "payments",
                column: "period_id");

            migrationBuilder.CreateIndex(
                name: "ix_payments_problem_id",
                table: "payments",
                column: "problem_id");

            migrationBuilder.CreateIndex(
                name: "ix_payments_retry_of",
                table: "payments",
                column: "retry_of");

            migrationBuilder.CreateIndex(
                name: "ix_payments_state_created_at",
                table: "payments",
                columns: new[] { "state", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_payments_supplier_id",
                table: "payments",
                column: "supplier_id");

            migrationBuilder.CreateIndex(
                name: "ix_periods_household_id",
                table: "periods",
                column: "household_id");

            migrationBuilder.CreateIndex(
                name: "ix_periods_kind_household_id",
                table: "periods",
                columns: new[] { "kind", "household_id" },
                unique: true,
                filter: "state = 'Active' and household_id is not null");

            migrationBuilder.CreateIndex(
                name: "ix_periods_kind_supplier_id",
                table: "periods",
                columns: new[] { "kind", "supplier_id" },
                unique: true,
                filter: "state = 'Active' and supplier_id is not null");

            migrationBuilder.CreateIndex(
                name: "ix_periods_state_ends_at",
                table: "periods",
                columns: new[] { "state", "ends_at" });

            migrationBuilder.CreateIndex(
                name: "ix_periods_supplier_id",
                table: "periods",
                column: "supplier_id");

            migrationBuilder.CreateIndex(
                name: "ix_pickup_points_supplier_id_name",
                table: "pickup_points",
                columns: new[] { "supplier_id", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_record_events_supplier_id_at",
                table: "record_events",
                columns: new[] { "supplier_id", "at" });

            migrationBuilder.CreateIndex(
                name: "ix_record_events_supplier_id_supplier_order_id",
                table: "record_events",
                columns: new[] { "supplier_id", "supplier_order_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_record_events_supplier_order_id",
                table: "record_events",
                column: "supplier_order_id");

            migrationBuilder.CreateIndex(
                name: "ix_test_provider_ops_ref",
                table: "test_provider_ops",
                column: "ref",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_groups_bids_winning_bid_id",
                table: "groups",
                column: "winning_bid_id",
                principalTable: "bids",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_history_suppliers_supplier_id",
                table: "history",
                column: "supplier_id",
                principalTable: "suppliers",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_orders_groups_group_id",
                table: "orders",
                column: "group_id",
                principalTable: "groups",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_orders_pickup_points_pickup_point_id",
                table: "orders",
                column: "pickup_point_id",
                principalTable: "pickup_points",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_orders_supplier_orders_supplier_order_id",
                table: "orders",
                column: "supplier_order_id",
                principalTable: "supplier_orders",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_orders_wishes_wish_id",
                table: "orders",
                column: "wish_id",
                principalTable: "wishes",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_problems_orders_order_id",
                table: "problems",
                column: "order_id",
                principalTable: "orders",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_supplier_orders_bids_bid_id",
                table: "supplier_orders",
                column: "bid_id",
                principalTable: "bids",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_suppliers_users_user_id",
                table: "suppliers",
                column: "user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_groups_bids_winning_bid_id",
                table: "groups");

            migrationBuilder.DropForeignKey(
                name: "fk_history_suppliers_supplier_id",
                table: "history");

            migrationBuilder.DropForeignKey(
                name: "fk_orders_groups_group_id",
                table: "orders");

            migrationBuilder.DropForeignKey(
                name: "fk_orders_pickup_points_pickup_point_id",
                table: "orders");

            migrationBuilder.DropForeignKey(
                name: "fk_orders_supplier_orders_supplier_order_id",
                table: "orders");

            migrationBuilder.DropForeignKey(
                name: "fk_orders_wishes_wish_id",
                table: "orders");

            migrationBuilder.DropForeignKey(
                name: "fk_problems_orders_order_id",
                table: "problems");

            migrationBuilder.DropForeignKey(
                name: "fk_supplier_orders_bids_bid_id",
                table: "supplier_orders");

            migrationBuilder.DropForeignKey(
                name: "fk_suppliers_users_user_id",
                table: "suppliers");

            migrationBuilder.DropTable(
                name: "bid_versions");

            migrationBuilder.DropTable(
                name: "categories");

            migrationBuilder.DropTable(
                name: "checkouts");

            migrationBuilder.DropTable(
                name: "demo_bids");

            migrationBuilder.DropTable(
                name: "pass_ons");

            migrationBuilder.DropTable(
                name: "password_requests");

            migrationBuilder.DropTable(
                name: "payments");

            migrationBuilder.DropTable(
                name: "record_events");

            migrationBuilder.DropTable(
                name: "test_provider_methods");

            migrationBuilder.DropTable(
                name: "test_provider_ops");

            migrationBuilder.DropTable(
                name: "bids");

            migrationBuilder.DropTable(
                name: "periods");

            migrationBuilder.DropTable(
                name: "pickup_points");

            migrationBuilder.DropCheckConstraint(
                name: "ck_wishes_group",
                table: "wishes");

            migrationBuilder.DropIndex(
                name: "ix_suppliers_company_code",
                table: "suppliers");

            migrationBuilder.DropIndex(
                name: "ix_suppliers_state",
                table: "suppliers");

            migrationBuilder.DropIndex(
                name: "ix_suppliers_user_id",
                table: "suppliers");

            migrationBuilder.DropCheckConstraint(
                name: "ck_suppliers_company_code",
                table: "suppliers");

            migrationBuilder.DropCheckConstraint(
                name: "ck_suppliers_door",
                table: "suppliers");

            migrationBuilder.DropIndex(
                name: "ix_supplier_orders_group_id",
                table: "supplier_orders");

            migrationBuilder.DropIndex(
                name: "ix_supplier_orders_state_accept_until",
                table: "supplier_orders");

            migrationBuilder.DropIndex(
                name: "ix_supplier_orders_supplier_id_state",
                table: "supplier_orders");

            migrationBuilder.DropIndex(
                name: "ix_problems_state_answer_until",
                table: "problems");

            migrationBuilder.DropIndex(
                name: "ix_problems_state_decide_until",
                table: "problems");

            migrationBuilder.DropCheckConstraint(
                name: "ck_problems_quantity",
                table: "problems");

            migrationBuilder.DropIndex(
                name: "ix_orders_code",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_orders_group_id_state",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_orders_household_id_state",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_orders_pickup_point_id",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_orders_state_report_until",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_orders_supplier_order_id_state",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_orders_wish_id_group_id",
                table: "orders");

            migrationBuilder.DropCheckConstraint(
                name: "ck_orders_refunded",
                table: "orders");

            migrationBuilder.DropCheckConstraint(
                name: "ck_orders_stars",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_history_supplier_id_id",
                table: "history");

            migrationBuilder.DropIndex(
                name: "ix_groups_area_id",
                table: "groups");

            migrationBuilder.DropIndex(
                name: "ix_groups_product_id_area_id_day",
                table: "groups");

            migrationBuilder.DropIndex(
                name: "ix_groups_state_answer_until",
                table: "groups");

            migrationBuilder.DropIndex(
                name: "ix_groups_state_ends_at",
                table: "groups");

            migrationBuilder.DropIndex(
                name: "ix_groups_state_opens_at",
                table: "groups");

            migrationBuilder.DropColumn(
                name: "asked_reason",
                table: "wishes");

            migrationBuilder.DropColumn(
                name: "keep_wish",
                table: "wishes");

            migrationBuilder.DropColumn(
                name: "stop_told_for",
                table: "wishes");

            migrationBuilder.DropColumn(
                name: "way",
                table: "wishes");

            migrationBuilder.DropColumn(
                name: "card_ref",
                table: "suppliers");

            migrationBuilder.DropColumn(
                name: "card_saved_at",
                table: "suppliers");

            migrationBuilder.DropColumn(
                name: "company_code",
                table: "suppliers");

            migrationBuilder.DropColumn(
                name: "counting_from",
                table: "suppliers");

            migrationBuilder.DropColumn(
                name: "demo_accepts",
                table: "suppliers");

            migrationBuilder.DropColumn(
                name: "door_area_ids",
                table: "suppliers");

            migrationBuilder.DropColumn(
                name: "door_from",
                table: "suppliers");

            migrationBuilder.DropColumn(
                name: "door_to",
                table: "suppliers");

            migrationBuilder.DropColumn(
                name: "payout_ref",
                table: "suppliers");

            migrationBuilder.DropColumn(
                name: "state",
                table: "suppliers");

            migrationBuilder.DropColumn(
                name: "suspended_until",
                table: "suppliers");

            migrationBuilder.DropColumn(
                name: "terms_at",
                table: "suppliers");

            migrationBuilder.DropColumn(
                name: "user_id",
                table: "suppliers");

            migrationBuilder.DropColumn(
                name: "last_tick_at",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "rules",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "admin_reason",
                table: "problems");

            migrationBuilder.DropColumn(
                name: "answer_until",
                table: "problems");

            migrationBuilder.DropColumn(
                name: "decide_until",
                table: "problems");

            migrationBuilder.DropColumn(
                name: "decided_at",
                table: "problems");

            migrationBuilder.DropColumn(
                name: "refund",
                table: "problems");

            migrationBuilder.DropColumn(
                name: "amount",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "cancel_until",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "commission",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "confirmed_at",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "delivered",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "delivery_day",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "door_from",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "door_to",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "group_id",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "handed_over_at",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "hold_number",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "hold_ref",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "not_collected_at",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "paid_out_at",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "payout",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "pickup_point_id",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "plus_return",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "rated_at",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "rating_text",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "refunded_quantity",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "second_try_day",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "stars",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "supplier_order_id",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "take_ref",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "wish_id",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "card_ref",
                table: "households");

            migrationBuilder.DropColumn(
                name: "answer_until",
                table: "groups");

            migrationBuilder.DropColumn(
                name: "ceiling",
                table: "groups");

            migrationBuilder.DropColumn(
                name: "commission_percent",
                table: "groups");

            migrationBuilder.DropColumn(
                name: "eligible",
                table: "groups");

            migrationBuilder.DropColumn(
                name: "opens_at",
                table: "groups");

            migrationBuilder.DropColumn(
                name: "price",
                table: "groups");

            migrationBuilder.DropColumn(
                name: "quantity_at_end",
                table: "groups");

            migrationBuilder.DropColumn(
                name: "rules",
                table: "groups");

            migrationBuilder.DropColumn(
                name: "shop_seen_on",
                table: "groups");

            migrationBuilder.DropSequence(
                name: "bid_seq");

            migrationBuilder.RenameColumn(
                name: "warned_for",
                table: "suppliers",
                newName: "note");

            migrationBuilder.RenameColumn(
                name: "suspended_reason",
                table: "suppliers",
                newName: "email");

            migrationBuilder.RenameColumn(
                name: "suspended_by_admin",
                table: "suppliers",
                newName: "active");

            migrationBuilder.RenameColumn(
                name: "told_day_before",
                table: "supplier_orders",
                newName: "refuse_until_collected");

            migrationBuilder.RenameColumn(
                name: "price",
                table: "supplier_orders",
                newName: "goods_price");

            migrationBuilder.RenameColumn(
                name: "delivering_at",
                table: "supplier_orders",
                newName: "refuse_until");

            migrationBuilder.RenameColumn(
                name: "cancelled_at",
                table: "supplier_orders",
                newName: "reduced_at");

            migrationBuilder.RenameColumn(
                name: "cancel_reason",
                table: "supplier_orders",
                newName: "move_reason");

            migrationBuilder.RenameColumn(
                name: "bid_id",
                table: "supplier_orders",
                newName: "offer_id");

            migrationBuilder.RenameColumn(
                name: "accepted_at",
                table: "supplier_orders",
                newName: "moved_at");

            migrationBuilder.RenameColumn(
                name: "accept_until",
                table: "supplier_orders",
                newName: "issue_at");

            migrationBuilder.RenameIndex(
                name: "ix_supplier_orders_bid_id",
                table: "supplier_orders",
                newName: "ix_supplier_orders_offer_id");

            migrationBuilder.RenameColumn(
                name: "supplier_reason",
                table: "problems",
                newName: "answer");

            migrationBuilder.RenameColumn(
                name: "quantity",
                table: "problems",
                newName: "amount");

            migrationBuilder.RenameColumn(
                name: "order_id",
                table: "problems",
                newName: "line_id");

            migrationBuilder.RenameColumn(
                name: "decided_quantity",
                table: "problems",
                newName: "accepted_amount");

            migrationBuilder.RenameIndex(
                name: "ix_problems_order_id",
                table: "problems",
                newName: "ix_problems_line_id");

            migrationBuilder.RenameColumn(
                name: "wrong_codes",
                table: "orders",
                newName: "area_id");

            migrationBuilder.RenameColumn(
                name: "way",
                table: "orders",
                newName: "pickup_name");

            migrationBuilder.RenameColumn(
                name: "taken_at",
                table: "orders",
                newName: "packed_at");

            migrationBuilder.RenameColumn(
                name: "report_until",
                table: "orders",
                newName: "collected_at");

            migrationBuilder.RenameColumn(
                name: "refunded",
                table: "orders",
                newName: "lines_total");

            migrationBuilder.RenameColumn(
                name: "ready_at",
                table: "orders",
                newName: "collect_by");

            migrationBuilder.RenameColumn(
                name: "price",
                table: "orders",
                newName: "home_fee");

            migrationBuilder.RenameColumn(
                name: "plus",
                table: "orders",
                newName: "told_not_ready");

            migrationBuilder.RenameColumn(
                name: "late",
                table: "orders",
                newName: "home_free");

            migrationBuilder.RenameColumn(
                name: "notification_id",
                table: "messages",
                newName: "passed_on_by");

            migrationBuilder.RenameColumn(
                name: "card_saved_at",
                table: "households",
                newName: "not_collected_from");

            migrationBuilder.RenameColumn(
                name: "supplier_id",
                table: "history",
                newName: "actor_supplier_id");

            migrationBuilder.RenameColumn(
                name: "winning_bid_id",
                table: "groups",
                newName: "chosen_offer_id");

            migrationBuilder.RenameColumn(
                name: "waiting_for",
                table: "groups",
                newName: "stop_text");

            migrationBuilder.RenameColumn(
                name: "shop_source",
                table: "groups",
                newName: "deciding_reason");

            migrationBuilder.RenameColumn(
                name: "shop_price",
                table: "groups",
                newName: "final_price");

            migrationBuilder.RenameColumn(
                name: "reminded_at",
                table: "groups",
                newName: "decide_until");

            migrationBuilder.RenameColumn(
                name: "ends_at",
                table: "groups",
                newName: "arrived_at");

            migrationBuilder.RenameIndex(
                name: "ix_groups_winning_bid_id",
                table: "groups",
                newName: "ix_groups_chosen_offer_id");

            migrationBuilder.AlterColumn<string>(
                name: "phone",
                table: "suppliers",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AddColumn<DateOnly>(
                name: "agreed_day",
                table: "supplier_orders",
                type: "date",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.AddColumn<string>(
                name: "arrival_time",
                table: "supplier_orders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "arrived_at",
                table: "supplier_orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "arrived_quantity",
                table: "supplier_orders",
                type: "numeric(12,3)",
                precision: 12,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "confirm_until",
                table: "supplier_orders",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "confirmed_at",
                table: "supplier_orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "day",
                table: "supplier_orders",
                type: "date",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.AddColumn<decimal>(
                name: "delivery_cost",
                table: "supplier_orders",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateOnly>(
                name: "issue_day",
                table: "supplier_orders",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "issue_reason",
                table: "supplier_orders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ordered_quantity",
                table: "supplier_orders",
                type: "numeric(12,3)",
                precision: 12,
                scale: 3,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "paid_amount",
                table: "supplier_orders",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "paid_on",
                table: "supplier_orders",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "fee",
                table: "settings",
                type: "numeric(4,3)",
                precision: 4,
                scale: 3,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "home_fee",
                table: "settings",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "answered_by",
                table: "problems",
                type: "integer",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "code",
                table: "orders",
                type: "text",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "char(6)",
                oldNullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "credit_used",
                table: "orders",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateOnly>(
                name: "day",
                table: "orders",
                type: "date",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.AddColumn<decimal>(
                name: "home_charged",
                table: "orders",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "kind",
                table: "orders",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "pickup_address",
                table: "orders",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<TimeOnly>(
                name: "slot",
                table: "orders",
                type: "time without time zone",
                nullable: false,
                defaultValue: new TimeOnly(0, 0, 0));

            migrationBuilder.AlterColumn<int>(
                name: "household_id",
                table: "notifications",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.AddColumn<int>(
                name: "group_id",
                table: "messages",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "kind",
                table: "messages",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "passed_on_at",
                table: "messages",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "request_id",
                table: "messages",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "blocked_at",
                table: "households",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "credit_to_id",
                table: "households",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "preferred_slot",
                table: "households",
                type: "time without time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "fee",
                table: "groups",
                type: "numeric(4,3)",
                precision: 4,
                scale: 3,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "version",
                table: "groups",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "home_from",
                table: "areas",
                type: "time without time zone",
                nullable: false,
                defaultValue: new TimeOnly(0, 0, 0));

            migrationBuilder.AddColumn<TimeOnly>(
                name: "home_to",
                table: "areas",
                type: "time without time zone",
                nullable: false,
                defaultValue: new TimeOnly(0, 0, 0));

            migrationBuilder.AddColumn<string>(
                name: "pickup_address",
                table: "areas",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "pickup_name",
                table: "areas",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "slots",
                table: "areas",
                type: "jsonb",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "closed_days",
                columns: table => new
                {
                    product_id = table.Column<int>(type: "integer", nullable: false),
                    area_id = table.Column<int>(type: "integer", nullable: false),
                    day = table.Column<DateOnly>(type: "date", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_closed_days", x => new { x.product_id, x.area_id, x.day });
                    table.ForeignKey(
                        name: "fk_closed_days_areas_area_id",
                        column: x => x.area_id,
                        principalTable: "areas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_closed_days_products_product_id",
                        column: x => x.product_id,
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "collection_choices",
                columns: table => new
                {
                    household_id = table.Column<int>(type: "integer", nullable: false),
                    area_id = table.Column<int>(type: "integer", nullable: false),
                    day = table.Column<DateOnly>(type: "date", nullable: false),
                    address = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    kind = table.Column<string>(type: "text", nullable: false),
                    phone = table.Column<string>(type: "text", nullable: true),
                    slot = table.Column<TimeOnly>(type: "time without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_collection_choices", x => new { x.household_id, x.area_id, x.day });
                    table.ForeignKey(
                        name: "fk_collection_choices_areas_area_id",
                        column: x => x.area_id,
                        principalTable: "areas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_collection_choices_households_household_id",
                        column: x => x.household_id,
                        principalTable: "households",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "credit_entries",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    order_id = table.Column<int>(type: "integer", nullable: true),
                    problem_id = table.Column<int>(type: "integer", nullable: true),
                    amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    by_user = table.Column<int>(type: "integer", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    household_id = table.Column<int>(type: "integer", nullable: false),
                    kind = table.Column<string>(type: "text", nullable: false),
                    other_household_id = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_credit_entries", x => x.id);
                    table.ForeignKey(
                        name: "fk_credit_entries_households_household_id",
                        column: x => x.household_id,
                        principalTable: "households",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_credit_entries_households_other_household_id",
                        column: x => x.other_household_id,
                        principalTable: "households",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_credit_entries_orders_order_id",
                        column: x => x.order_id,
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_credit_entries_problems_problem_id",
                        column: x => x.problem_id,
                        principalTable: "problems",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_credit_entries_users_by_user",
                        column: x => x.by_user,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "final_offers",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    group_id = table.Column<int>(type: "integer", nullable: false),
                    supplier_id = table.Column<int>(type: "integer", nullable: false),
                    answer_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    asked_again_because = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    day = table.Column<DateOnly>(type: "date", nullable: false),
                    delivery_cost = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    goods_price = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    price = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    quantity = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    reminded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    round = table.Column<int>(type: "integer", nullable: false),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    shop_price = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    shop_price_id = table.Column<int>(type: "integer", nullable: true),
                    shop_seen_on = table.Column<DateOnly>(type: "date", nullable: true),
                    shop_source = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_final_offers", x => x.id);
                    table.ForeignKey(
                        name: "fk_final_offers_groups_group_id",
                        column: x => x.group_id,
                        principalTable: "groups",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_final_offers_shop_prices_shop_price_id",
                        column: x => x.shop_price_id,
                        principalTable: "shop_prices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_final_offers_suppliers_supplier_id",
                        column: x => x.supplier_id,
                        principalTable: "suppliers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "order_lines",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    group_id = table.Column<int>(type: "integer", nullable: false),
                    order_id = table.Column<int>(type: "integer", nullable: false),
                    product_id = table.Column<int>(type: "integer", nullable: false),
                    supplier_order_id = table.Column<int>(type: "integer", nullable: false),
                    wish_id = table.Column<int>(type: "integer", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    kept_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    moved_from = table.Column<DateOnly>(type: "date", nullable: true),
                    ordered_amount = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    price = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    rating_text = table.Column<string>(type: "text", nullable: true),
                    reason = table.Column<string>(type: "text", nullable: true),
                    shop_price = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    shop_seen_on = table.Column<DateOnly>(type: "date", nullable: true),
                    shop_source = table.Column<string>(type: "text", nullable: true),
                    stars = table.Column<int>(type: "integer", nullable: true),
                    state = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_order_lines", x => x.id);
                    table.CheckConstraint("ck_order_lines_amount", "amount between 0 and ordered_amount");
                    table.ForeignKey(
                        name: "fk_order_lines_groups_group_id",
                        column: x => x.group_id,
                        principalTable: "groups",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_order_lines_orders_order_id",
                        column: x => x.order_id,
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_order_lines_products_product_id",
                        column: x => x.product_id,
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_order_lines_supplier_orders_supplier_order_id",
                        column: x => x.supplier_order_id,
                        principalTable: "supplier_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_order_lines_wishes_wish_id",
                        column: x => x.wish_id,
                        principalTable: "wishes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "requests",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    group_id = table.Column<int>(type: "integer", nullable: false),
                    supplier_id = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    deadline = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    decline_reason = table.Column<string>(type: "text", nullable: true),
                    decline_text = table.Column<string>(type: "text", nullable: true),
                    first_opened_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    link_version = table.Column<int>(type: "integer", nullable: false),
                    state = table.Column<string>(type: "text", nullable: false),
                    steps = table.Column<string>(type: "jsonb", nullable: false),
                    text = table.Column<string>(type: "text", nullable: false),
                    token_hash = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_requests", x => x.id);
                    table.ForeignKey(
                        name: "fk_requests_groups_group_id",
                        column: x => x.group_id,
                        principalTable: "groups",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_requests_suppliers_supplier_id",
                        column: x => x.supplier_id,
                        principalTable: "suppliers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "wish_answers",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    final_offer_id = table.Column<int>(type: "integer", nullable: false),
                    wish_id = table.Column<int>(type: "integer", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    answer = table.Column<string>(type: "text", nullable: true),
                    answered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    answered_by = table.Column<int>(type: "integer", nullable: true),
                    automatic = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    household_id = table.Column<int>(type: "integer", nullable: false),
                    keep_wish = table.Column<bool>(type: "boolean", nullable: false),
                    result = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_wish_answers", x => x.id);
                    table.ForeignKey(
                        name: "fk_wish_answers_final_offers_final_offer_id",
                        column: x => x.final_offer_id,
                        principalTable: "final_offers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_wish_answers_households_household_id",
                        column: x => x.household_id,
                        principalTable: "households",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_wish_answers_users_answered_by",
                        column: x => x.answered_by,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_wish_answers_wishes_wish_id",
                        column: x => x.wish_id,
                        principalTable: "wishes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "offers",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    request_id = table.Column<int>(type: "integer", nullable: false),
                    answer_unseen = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    delivery_cost = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    earliest_day = table.Column<DateOnly>(type: "date", nullable: false),
                    first_received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    minimum = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    remark = table.Column<string>(type: "text", nullable: true),
                    round = table.Column<int>(type: "integer", nullable: false),
                    state = table.Column<string>(type: "text", nullable: false),
                    steps = table.Column<string>(type: "jsonb", nullable: false),
                    valid_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_offers", x => x.id);
                    table.ForeignKey(
                        name: "fk_offers_requests_request_id",
                        column: x => x.request_id,
                        principalTable: "requests",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "counter_offers",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    offer_id = table.Column<int>(type: "integer", nullable: false),
                    answered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    deadline = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    delivery_cost = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    fact = table.Column<string>(type: "text", nullable: true),
                    goods_price = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    made_by = table.Column<int>(type: "integer", nullable: true),
                    number = table.Column<int>(type: "integer", nullable: false),
                    quantity = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    round_number = table.Column<int>(type: "integer", nullable: true),
                    state = table.Column<string>(type: "text", nullable: false),
                    text = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_counter_offers", x => x.id);
                    table.ForeignKey(
                        name: "fk_counter_offers_offers_offer_id",
                        column: x => x.offer_id,
                        principalTable: "offers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_counter_offers_users_made_by",
                        column: x => x.made_by,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "offer_rounds",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    by_operator = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    delivery_cost = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    earliest_day = table.Column<DateOnly>(type: "date", nullable: false),
                    kind = table.Column<string>(type: "text", nullable: false),
                    minimum = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    number = table.Column<int>(type: "integer", nullable: false),
                    offer_id = table.Column<int>(type: "integer", nullable: false),
                    remark = table.Column<string>(type: "text", nullable: true),
                    steps = table.Column<string>(type: "jsonb", nullable: false),
                    valid_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_offer_rounds", x => x.id);
                    table.ForeignKey(
                        name: "fk_offer_rounds_offers_offer_id",
                        column: x => x.offer_id,
                        principalTable: "offers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_wishes_group",
                table: "wishes",
                sql: "group_id is not null or state not in ('InGroup', 'Asked', 'Yes', 'Ordered')");

            migrationBuilder.CreateIndex(
                name: "ix_supplier_orders_group_id",
                table: "supplier_orders",
                column: "group_id",
                unique: true,
                filter: "state <> 'Cancelled'");

            migrationBuilder.CreateIndex(
                name: "ix_supplier_orders_state_day",
                table: "supplier_orders",
                columns: new[] { "state", "day" });

            migrationBuilder.CreateIndex(
                name: "ix_supplier_orders_supplier_id_ended_at",
                table: "supplier_orders",
                columns: new[] { "supplier_id", "ended_at" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_settings_fee",
                table: "settings",
                sql: "fee between 0 and 0.15");

            migrationBuilder.CreateIndex(
                name: "ix_problems_answered_by",
                table: "problems",
                column: "answered_by");

            migrationBuilder.CreateIndex(
                name: "ix_problems_state",
                table: "problems",
                column: "state");

            migrationBuilder.AddCheckConstraint(
                name: "ck_problems_amount",
                table: "problems",
                sql: "amount > 0");

            migrationBuilder.CreateIndex(
                name: "ix_orders_area_id_day",
                table: "orders",
                columns: new[] { "area_id", "day" });

            migrationBuilder.CreateIndex(
                name: "ix_orders_code",
                table: "orders",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_orders_household_id_area_id_day",
                table: "orders",
                columns: new[] { "household_id", "area_id", "day" },
                unique: true,
                filter: "state in ('Planned', 'Packed')");

            migrationBuilder.CreateIndex(
                name: "ix_orders_household_id_day",
                table: "orders",
                columns: new[] { "household_id", "day" });

            migrationBuilder.CreateIndex(
                name: "ix_messages_group_id",
                table: "messages",
                column: "group_id");

            migrationBuilder.CreateIndex(
                name: "ix_messages_passed_on_by",
                table: "messages",
                column: "passed_on_by");

            migrationBuilder.CreateIndex(
                name: "ix_messages_request_id",
                table: "messages",
                column: "request_id");

            migrationBuilder.CreateIndex(
                name: "ix_households_credit_to_id",
                table: "households",
                column: "credit_to_id");

            migrationBuilder.CreateIndex(
                name: "ix_history_actor_supplier_id",
                table: "history",
                column: "actor_supplier_id");

            migrationBuilder.CreateIndex(
                name: "ix_groups_area_id_state",
                table: "groups",
                columns: new[] { "area_id", "state" });

            migrationBuilder.CreateIndex(
                name: "ix_groups_product_id_area_id_day",
                table: "groups",
                columns: new[] { "product_id", "area_id", "day" },
                unique: true,
                filter: "state = 'Open'");

            migrationBuilder.CreateIndex(
                name: "ix_groups_state_closes_at",
                table: "groups",
                columns: new[] { "state", "closes_at" });

            migrationBuilder.CreateIndex(
                name: "ix_closed_days_area_id",
                table: "closed_days",
                column: "area_id");

            migrationBuilder.CreateIndex(
                name: "ix_collection_choices_area_id",
                table: "collection_choices",
                column: "area_id");

            migrationBuilder.CreateIndex(
                name: "ix_counter_offers_made_by",
                table: "counter_offers",
                column: "made_by");

            migrationBuilder.CreateIndex(
                name: "ix_counter_offers_offer_id",
                table: "counter_offers",
                column: "offer_id",
                unique: true,
                filter: "state = 'Waiting'");

            migrationBuilder.CreateIndex(
                name: "ix_counter_offers_offer_id_number",
                table: "counter_offers",
                columns: new[] { "offer_id", "number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_counter_offers_state_deadline",
                table: "counter_offers",
                columns: new[] { "state", "deadline" });

            migrationBuilder.CreateIndex(
                name: "ix_credit_entries_by_user",
                table: "credit_entries",
                column: "by_user");

            migrationBuilder.CreateIndex(
                name: "ix_credit_entries_household_id",
                table: "credit_entries",
                column: "household_id");

            migrationBuilder.CreateIndex(
                name: "ix_credit_entries_order_id",
                table: "credit_entries",
                column: "order_id");

            migrationBuilder.CreateIndex(
                name: "ix_credit_entries_other_household_id",
                table: "credit_entries",
                column: "other_household_id");

            migrationBuilder.CreateIndex(
                name: "ix_credit_entries_problem_id",
                table: "credit_entries",
                column: "problem_id",
                unique: true,
                filter: "kind = 'Given'");

            migrationBuilder.CreateIndex(
                name: "ix_final_offers_answer_until",
                table: "final_offers",
                column: "answer_until");

            migrationBuilder.CreateIndex(
                name: "ix_final_offers_group_id_round",
                table: "final_offers",
                columns: new[] { "group_id", "round" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_final_offers_shop_price_id",
                table: "final_offers",
                column: "shop_price_id");

            migrationBuilder.CreateIndex(
                name: "ix_final_offers_supplier_id",
                table: "final_offers",
                column: "supplier_id");

            migrationBuilder.CreateIndex(
                name: "ix_offer_rounds_offer_id_number",
                table: "offer_rounds",
                columns: new[] { "offer_id", "number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_offers_request_id",
                table: "offers",
                column: "request_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_offers_state_valid_until",
                table: "offers",
                columns: new[] { "state", "valid_until" });

            migrationBuilder.CreateIndex(
                name: "ix_order_lines_group_id",
                table: "order_lines",
                column: "group_id");

            migrationBuilder.CreateIndex(
                name: "ix_order_lines_order_id",
                table: "order_lines",
                column: "order_id");

            migrationBuilder.CreateIndex(
                name: "ix_order_lines_product_id",
                table: "order_lines",
                column: "product_id");

            migrationBuilder.CreateIndex(
                name: "ix_order_lines_supplier_order_id",
                table: "order_lines",
                column: "supplier_order_id");

            migrationBuilder.CreateIndex(
                name: "ix_order_lines_wish_id",
                table: "order_lines",
                column: "wish_id",
                unique: true,
                filter: "state <> 'Cancelled'");

            migrationBuilder.CreateIndex(
                name: "ix_requests_group_id_supplier_id",
                table: "requests",
                columns: new[] { "group_id", "supplier_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_requests_state_deadline",
                table: "requests",
                columns: new[] { "state", "deadline" });

            migrationBuilder.CreateIndex(
                name: "ix_requests_supplier_id",
                table: "requests",
                column: "supplier_id");

            migrationBuilder.CreateIndex(
                name: "ix_requests_token_hash",
                table: "requests",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_wish_answers_answered_by",
                table: "wish_answers",
                column: "answered_by");

            migrationBuilder.CreateIndex(
                name: "ix_wish_answers_final_offer_id_wish_id",
                table: "wish_answers",
                columns: new[] { "final_offer_id", "wish_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_wish_answers_household_id",
                table: "wish_answers",
                column: "household_id");

            migrationBuilder.CreateIndex(
                name: "ix_wish_answers_wish_id",
                table: "wish_answers",
                column: "wish_id");

            migrationBuilder.AddForeignKey(
                name: "fk_groups_offers_chosen_offer_id",
                table: "groups",
                column: "chosen_offer_id",
                principalTable: "offers",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_history_suppliers_actor_supplier_id",
                table: "history",
                column: "actor_supplier_id",
                principalTable: "suppliers",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_households_households_credit_to_id",
                table: "households",
                column: "credit_to_id",
                principalTable: "households",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_messages_groups_group_id",
                table: "messages",
                column: "group_id",
                principalTable: "groups",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_messages_requests_request_id",
                table: "messages",
                column: "request_id",
                principalTable: "requests",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_messages_users_passed_on_by",
                table: "messages",
                column: "passed_on_by",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_orders_areas_area_id",
                table: "orders",
                column: "area_id",
                principalTable: "areas",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_problems_order_lines_line_id",
                table: "problems",
                column: "line_id",
                principalTable: "order_lines",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_problems_users_answered_by",
                table: "problems",
                column: "answered_by",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_supplier_orders_offers_offer_id",
                table: "supplier_orders",
                column: "offer_id",
                principalTable: "offers",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
