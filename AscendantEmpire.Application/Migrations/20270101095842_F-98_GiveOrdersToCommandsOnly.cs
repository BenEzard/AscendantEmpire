using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class F98_GiveOrdersToCommandsOnly : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // No defaultValue, so this fails on an order that names a Unit instead of turning its null into 0.
            migrationBuilder.DropForeignKey(
                name: "FK_ForceOrders_UnitInstances_UnitInstanceId",
                schema: "units",
                table: "ForceOrders");

            migrationBuilder.DropIndex(
                name: "IX_ForceOrders_CommandId",
                schema: "units",
                table: "ForceOrders");

            migrationBuilder.DropIndex(
                name: "IX_ForceOrders_CommandId_OrderStatus",
                schema: "units",
                table: "ForceOrders");

            migrationBuilder.DropIndex(
                name: "IX_ForceOrders_GameId_UnitInstanceId_OrderStatus",
                schema: "units",
                table: "ForceOrders");

            migrationBuilder.DropIndex(
                name: "IX_ForceOrders_UnitInstanceId",
                schema: "units",
                table: "ForceOrders");

            migrationBuilder.DropIndex(
                name: "IX_ForceOrders_UnitInstanceId_OrderStatus",
                schema: "units",
                table: "ForceOrders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ForceOrders_UnitOrCommandXor",
                schema: "units",
                table: "ForceOrders");

            migrationBuilder.DropColumn(
                name: "UnitInstanceId",
                schema: "units",
                table: "ForceOrders");

            migrationBuilder.AlterColumn<int>(
                name: "CommandId",
                schema: "units",
                table: "ForceOrders",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ForceOrders_CommandId",
                schema: "units",
                table: "ForceOrders",
                column: "CommandId");

            migrationBuilder.CreateIndex(
                name: "IX_ForceOrders_CommandId_OrderStatus",
                schema: "units",
                table: "ForceOrders",
                columns: new[] { "CommandId", "OrderStatus" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ForceOrders_CommandId",
                schema: "units",
                table: "ForceOrders");

            migrationBuilder.DropIndex(
                name: "IX_ForceOrders_CommandId_OrderStatus",
                schema: "units",
                table: "ForceOrders");

            migrationBuilder.AlterColumn<int>(
                name: "CommandId",
                schema: "units",
                table: "ForceOrders",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<int>(
                name: "UnitInstanceId",
                schema: "units",
                table: "ForceOrders",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ForceOrders_CommandId",
                schema: "units",
                table: "ForceOrders",
                column: "CommandId",
                filter: "[CommandId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ForceOrders_CommandId_OrderStatus",
                schema: "units",
                table: "ForceOrders",
                columns: new[] { "CommandId", "OrderStatus" },
                filter: "[CommandId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ForceOrders_GameId_UnitInstanceId_OrderStatus",
                schema: "units",
                table: "ForceOrders",
                columns: new[] { "GameId", "UnitInstanceId", "OrderStatus" });

            migrationBuilder.CreateIndex(
                name: "IX_ForceOrders_UnitInstanceId",
                schema: "units",
                table: "ForceOrders",
                column: "UnitInstanceId");

            migrationBuilder.CreateIndex(
                name: "IX_ForceOrders_UnitInstanceId_OrderStatus",
                schema: "units",
                table: "ForceOrders",
                columns: new[] { "UnitInstanceId", "OrderStatus" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_ForceOrders_UnitOrCommandXor",
                schema: "units",
                table: "ForceOrders",
                sql: "([UnitInstanceId] IS NOT NULL AND [CommandId] IS NULL) OR ([UnitInstanceId] IS NULL AND [CommandId] IS NOT NULL)");

            migrationBuilder.AddForeignKey(
                name: "FK_ForceOrders_UnitInstances_UnitInstanceId",
                schema: "units",
                table: "ForceOrders",
                column: "UnitInstanceId",
                principalSchema: "units",
                principalTable: "UnitInstances",
                principalColumn: "Id");
        }
    }
}
