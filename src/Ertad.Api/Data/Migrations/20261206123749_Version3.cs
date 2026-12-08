using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ertad.Data.Migrations
{
    /// <inheritdoc />
    public partial class Version3 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "from_shop_price",
                table: "wishes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "auto_accept",
                table: "suppliers",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "from_shop_price",
                table: "subscription_items",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "reviewed_at",
                table: "periods",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "next_try_at",
                table: "payments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "tries",
                table: "payments",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<string>(
                name: "text",
                table: "pass_ons",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "last_day_told",
                table: "orders",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "new_way",
                table: "orders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "rate_from",
                table: "orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ceiling_from_shop",
                table: "groups",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "won_at",
                table: "bids",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_wishes_from_shop_price",
                table: "wishes",
                sql: "not from_shop_price or auto_buy");

            migrationBuilder.AddCheckConstraint(
                name: "ck_subscription_items_from_shop_price",
                table: "subscription_items",
                sql: "not from_shop_price or auto_buy");

            migrationBuilder.CreateIndex(
                name: "ix_payments_next_try_at",
                table: "payments",
                column: "next_try_at",
                filter: "next_try_at is not null");

            migrationBuilder.CreateIndex(
                name: "ix_orders_cancel_until",
                table: "orders",
                column: "cancel_until",
                filter: "new_way is not null");

            migrationBuilder.AddCheckConstraint(
                name: "ck_orders_new_way",
                table: "orders",
                sql: "new_way is null or state = 'Ordered'");

            migrationBuilder.CreateIndex(
                name: "ix_bids_supplier_id_state_won_at",
                table: "bids",
                columns: new[] { "supplier_id", "state", "won_at" });

            // TECHNICAL.md 0: data kept; after the new columns, before the drops.
            migrationBuilder.Sql("""
                UPDATE bids b SET won_at = g.ends_at FROM groups g WHERE b.group_id = g.id AND b.state = 'Won';
                UPDATE orders SET rate_from = confirmed_at WHERE confirmed_at IS NOT NULL;
                UPDATE payments r SET tries = 1 + (SELECT count(*) FROM payments c WHERE c.key LIKE r.key || '#%') WHERE r.retry_of IS NULL;
                UPDATE payments SET reason = 'NoSupplier' WHERE reason = 'SupplierCancelled';
                UPDATE supplier_orders SET cancel_reason = 'NoSupplier' WHERE cancel_reason = 'SupplierCancelled';
                UPDATE orders SET state = 'NotCollected' WHERE state = 'PaidOut' AND not_collected_at IS NOT NULL;
                UPDATE settings SET rules = (rules - 'freeAuctions') || '{"freeWins":5,"plusFee":2.00,"plusReturnPercent":1.5,"ceilingMarginPercent":5}';
                UPDATE groups SET rules = (rules - 'freeAuctions') || '{"freeWins":5,"plusFee":2.00,"ceilingMarginPercent":5}' WHERE rules IS NOT NULL;
                UPDATE groups g SET rules = g.rules || jsonb_build_object('plusReturnPercent', coalesce((g.rules->>'plusReturnPercent')::numeric, 50) * b.commission_percent / 100) FROM bids b WHERE b.id = g.winning_bid_id AND g.rules IS NOT NULL AND EXISTS (SELECT 1 FROM orders o WHERE o.group_id = g.id AND o.plus AND o.taken_at IS NOT NULL AND o.paid_out_at IS NULL);
                UPDATE groups g SET rules = g.rules || '{"plusReturnPercent":1.5}' WHERE g.rules IS NOT NULL AND NOT EXISTS (SELECT 1 FROM orders o WHERE o.group_id = g.id AND o.plus AND o.taken_at IS NOT NULL AND o.paid_out_at IS NULL);
                UPDATE groups SET rules = rules || '{"plusOn":false}' WHERE rules IS NOT NULL AND state IN ('Auction', 'Answering') AND coalesce(commission_percent, 0) - (rules->>'proReduction')::numeric < 1.5;
                UPDATE orders o SET plus = false FROM groups g WHERE o.group_id = g.id AND o.taken_at IS NULL AND (g.rules->>'plusOn')::boolean IS NOT TRUE;
                UPDATE periods SET reviewed_at = now() WHERE kind = 'Plus' AND state <> 'Active';
                """);

            migrationBuilder.DropIndex(
                name: "ix_bids_supplier_id",
                table: "bids");

            migrationBuilder.DropColumn(
                name: "cancel_text",
                table: "supplier_orders");

            migrationBuilder.DropColumn(
                name: "eligible",
                table: "groups");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_wishes_from_shop_price",
                table: "wishes");

            migrationBuilder.DropCheckConstraint(
                name: "ck_subscription_items_from_shop_price",
                table: "subscription_items");

            migrationBuilder.DropIndex(
                name: "ix_payments_next_try_at",
                table: "payments");

            migrationBuilder.DropIndex(
                name: "ix_orders_cancel_until",
                table: "orders");

            migrationBuilder.DropCheckConstraint(
                name: "ck_orders_new_way",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_bids_supplier_id_state_won_at",
                table: "bids");

            migrationBuilder.DropColumn(
                name: "from_shop_price",
                table: "wishes");

            migrationBuilder.DropColumn(
                name: "auto_accept",
                table: "suppliers");

            migrationBuilder.DropColumn(
                name: "from_shop_price",
                table: "subscription_items");

            migrationBuilder.DropColumn(
                name: "reviewed_at",
                table: "periods");

            migrationBuilder.DropColumn(
                name: "next_try_at",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "tries",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "text",
                table: "pass_ons");

            migrationBuilder.DropColumn(
                name: "last_day_told",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "new_way",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "rate_from",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "ceiling_from_shop",
                table: "groups");

            migrationBuilder.DropColumn(
                name: "won_at",
                table: "bids");

            migrationBuilder.AddColumn<string>(
                name: "cancel_text",
                table: "supplier_orders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<List<int>>(
                name: "eligible",
                table: "groups",
                type: "integer[]",
                nullable: false);

            migrationBuilder.CreateIndex(
                name: "ix_bids_supplier_id",
                table: "bids",
                column: "supplier_id");
        }
    }
}
