using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Parko.Migrations
{
    /// <inheritdoc />
    public partial class PaymentRequestMethodColumn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PaymentRequestMethod",
                table: "Cars",
                type: "nvarchar(8)",
                maxLength: 8,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PaymentRequestMethod",
                table: "Cars");
        }
    }
}
