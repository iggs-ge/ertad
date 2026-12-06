using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ertad.Data.Migrations
{
    /// <inheritdoc />
    public partial class FinalOfferAskedAgainBecause : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "asked_again_because",
                table: "final_offers",
                type: "text",
                nullable: true);
            // Rounds asked before: the reason was not kept, so the guess the Answers page made until now.
            migrationBuilder.Sql("""
                UPDATE final_offers f SET asked_again_because = CASE WHEN EXISTS (SELECT 1 FROM supplier_orders s WHERE s.group_id = f.group_id AND s.state = 'Cancelled')
                    THEN 'SupplierCancelled' ELSE 'PriceNotCovered' END WHERE f.round > 1;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "asked_again_because",
                table: "final_offers");
        }
    }
}
