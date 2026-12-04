using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Parko.Migrations
{
    /// <inheritdoc />
    public partial class PaymentResultAndBarrierFlow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "PaymentBarrierOpenedAt",
                table: "Cars",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PaymentCompletedAt",
                table: "Cars",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PaymentRejectedAt",
                table: "Cars",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PaymentBarrierOpenedAt",
                table: "Cars");

            migrationBuilder.DropColumn(
                name: "PaymentCompletedAt",
                table: "Cars");

            migrationBuilder.DropColumn(
                name: "PaymentRejectedAt",
                table: "Cars");
        }
    }
}
