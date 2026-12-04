using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Parko.Migrations
{
    /// <inheritdoc />
    public partial class RemoveUnusedVipBarrierFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "VipBarrierOpenedAt",
                table: "Cars");

            migrationBuilder.DropColumn(
                name: "VipExitRequestedAt",
                table: "Cars");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "VipBarrierOpenedAt",
                table: "Cars",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "VipExitRequestedAt",
                table: "Cars",
                type: "datetime2",
                nullable: true);
        }
    }
}
