using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class F63_UnitHomeSettlement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "HomeSettlementId",
                schema: "units",
                table: "UnitInstances",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_UnitInstances_HomeSettlementId",
                schema: "units",
                table: "UnitInstances",
                column: "HomeSettlementId",
                filter: "[HomeSettlementId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_UnitInstances_Settlements_HomeSettlementId",
                schema: "units",
                table: "UnitInstances",
                column: "HomeSettlementId",
                principalSchema: "settlement",
                principalTable: "Settlements",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_UnitInstances_Settlements_HomeSettlementId",
                schema: "units",
                table: "UnitInstances");

            migrationBuilder.DropIndex(
                name: "IX_UnitInstances_HomeSettlementId",
                schema: "units",
                table: "UnitInstances");

            migrationBuilder.DropColumn(
                name: "HomeSettlementId",
                schema: "units",
                table: "UnitInstances");
        }
    }
}
