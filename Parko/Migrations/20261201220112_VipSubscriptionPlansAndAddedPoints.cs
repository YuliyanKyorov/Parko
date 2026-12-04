using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Parko.Migrations
{
    /// <inheritdoc />
    public partial class VipSubscriptionPlansAndAddedPoints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_VipPoints_Points_Range",
                table: "VipPoints");

            migrationBuilder.AddColumn<int>(
                name: "AddedPoints",
                table: "VipPoints",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Plan",
                table: "VipPoints",
                type: "int",
                nullable: false,
                defaultValue: 40);

            migrationBuilder.AddCheckConstraint(
                name: "CK_VipPoints_AddedPoints_NonNegative",
                table: "VipPoints",
                sql: "[AddedPoints] >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_VipPoints_Plan_Allowed",
                table: "VipPoints",
                sql: "[Plan] IN (40, 60, 80)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_VipPoints_Points_Range",
                table: "VipPoints",
                sql: "[Points] >= 0 AND [Points] <= 80");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_VipPoints_AddedPoints_NonNegative",
                table: "VipPoints");

            migrationBuilder.DropCheckConstraint(
                name: "CK_VipPoints_Plan_Allowed",
                table: "VipPoints");

            migrationBuilder.DropCheckConstraint(
                name: "CK_VipPoints_Points_Range",
                table: "VipPoints");

            migrationBuilder.DropColumn(
                name: "AddedPoints",
                table: "VipPoints");

            migrationBuilder.DropColumn(
                name: "Plan",
                table: "VipPoints");

            migrationBuilder.AddCheckConstraint(
                name: "CK_VipPoints_Points_Range",
                table: "VipPoints",
                sql: "[Points] >= 0 AND [Points] <= 40");
        }
    }
}
