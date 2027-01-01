using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class F96_MakeUnitCommandRequired : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // No defaultValue, so this fails while an old game is still there instead of turning its nulls into 0.
            migrationBuilder.DropIndex(
                name: "IX_UnitInstances_CommandId",
                schema: "units",
                table: "UnitInstances");

            migrationBuilder.AlterColumn<int>(
                name: "CommandId",
                schema: "units",
                table: "UnitInstances",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "CommandId",
                schema: "units",
                table: "MovementHistory",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "CommandId",
                schema: "battle",
                table: "BattleMovementHistory",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_UnitInstances_CommandId",
                schema: "units",
                table: "UnitInstances",
                column: "CommandId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_UnitInstances_CommandId",
                schema: "units",
                table: "UnitInstances");

            migrationBuilder.AlterColumn<int>(
                name: "CommandId",
                schema: "units",
                table: "UnitInstances",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<int>(
                name: "CommandId",
                schema: "units",
                table: "MovementHistory",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<int>(
                name: "CommandId",
                schema: "battle",
                table: "BattleMovementHistory",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.CreateIndex(
                name: "IX_UnitInstances_CommandId",
                schema: "units",
                table: "UnitInstances",
                column: "CommandId",
                filter: "[CommandId] IS NOT NULL");
        }
    }
}
