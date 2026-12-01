using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Parko.Migrations
{
    /// <inheritdoc />
    public partial class UserPaymentApprovalFlow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PaymentMethod",
                table: "CashRegisterPayments",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "CASH");

            migrationBuilder.AddColumn<DateTime>(
                name: "PaymentApprovedAt",
                table: "Cars",
                type: "datetime2",
                nullable: true);

            migrationBuilder.Sql(
                "IF COL_LENGTH(N'[Cars]', N'PaymentMethod') IS NULL " +
                "ALTER TABLE [Cars] ADD [PaymentMethod] nvarchar(8) NULL;");

            migrationBuilder.AddColumn<decimal>(
                name: "PaymentQuote",
                table: "Cars",
                type: "decimal(8,2)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PaymentRequestedAt",
                table: "Cars",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PaymentMethod",
                table: "CashRegisterPayments");

            migrationBuilder.DropColumn(
                name: "PaymentApprovedAt",
                table: "Cars");

            migrationBuilder.DropColumn(
                name: "PaymentMethod",
                table: "Cars");

            migrationBuilder.DropColumn(
                name: "PaymentQuote",
                table: "Cars");

            migrationBuilder.DropColumn(
                name: "PaymentRequestedAt",
                table: "Cars");
        }
    }
}
