using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MK.Pharmacy.Migrations
{
    /// <inheritdoc />
    public partial class TaxRemoval : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Tax",
                table: "Transactions");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<float>(
                name: "Tax",
                table: "Transactions",
                type: "real",
                nullable: false,
                defaultValue: 0f);
        }
    }
}
