using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MK.Pharmacy.Migrations
{
    /// <inheritdoc />
    public partial class AttributeCashReceived : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<float>(
                name: "CashReceived",
                table: "Transactions",
                type: "real",
                nullable: false,
                defaultValue: 0f);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CashReceived",
                table: "Transactions");
        }
    }
}
