using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ertad.Data.Migrations
{
    /// <inheritdoc />
    public partial class SupplierPaidAmount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "paid_amount",
                table: "supplier_orders",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);
            // Payments made before: what was to pay then is not known any more, so the amount to pay now (Money.ToSupplier).
            migrationBuilder.Sql("UPDATE supplier_orders SET paid_amount = round(goods_price * arrived_quantity, 2) + delivery_cost WHERE paid_on IS NOT NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "paid_amount",
                table: "supplier_orders");
        }
    }
}
