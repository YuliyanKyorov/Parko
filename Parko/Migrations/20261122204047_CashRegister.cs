using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Parko.Migrations
{
    /// <inheritdoc />
    public partial class CashRegister : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CashRegisterShifts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StartedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ClosedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Total = table.Column<decimal>(type: "decimal(12,2)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CashRegisterShifts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CashRegisterPayments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CashRegisterShiftId = table.Column<int>(type: "int", nullable: false),
                    Vehicle = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    Model = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    UserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(8,2)", nullable: false),
                    PaidAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CashRegisterPayments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CashRegisterPayments_CashRegisterShifts_CashRegisterShiftId",
                        column: x => x.CashRegisterShiftId,
                        principalTable: "CashRegisterShifts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "CashRegisterShifts",
                columns: new[] { "Id", "ClosedAt", "StartedAt", "Total" },
                values: new object[] { 1, null, new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), 0m });

            migrationBuilder.Sql(
                """
                INSERT INTO [CashRegisterPayments]
                    ([CashRegisterShiftId], [Vehicle], [Model], [UserName], [Amount], [PaidAt])
                SELECT
                    1,
                    car.[Vehicle],
                    car.[Model],
                    account.[UserName],
                    car.[Price],
                    car.[ReleaseTime]
                FROM [Cars] AS car
                LEFT JOIN [AspNetUsers] AS account ON account.[Id] = car.[OwnerUserId]
                WHERE car.[ReleaseTime] IS NOT NULL AND car.[Price] IS NOT NULL;

                UPDATE [CashRegisterShifts]
                SET [Total] = COALESCE((
                    SELECT SUM(payment.[Amount])
                    FROM [CashRegisterPayments] AS payment
                    WHERE payment.[CashRegisterShiftId] = 1
                ), 0)
                WHERE [Id] = 1;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_CashRegisterPayments_CashRegisterShiftId_PaidAt",
                table: "CashRegisterPayments",
                columns: new[] { "CashRegisterShiftId", "PaidAt" });

            migrationBuilder.CreateIndex(
                name: "IX_CashRegisterShifts_ClosedAt",
                table: "CashRegisterShifts",
                column: "ClosedAt",
                unique: true,
                filter: "[ClosedAt] IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CashRegisterPayments");

            migrationBuilder.DropTable(
                name: "CashRegisterShifts");
        }
    }
}
