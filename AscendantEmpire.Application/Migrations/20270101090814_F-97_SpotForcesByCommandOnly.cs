using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class F97_SpotForcesByCommandOnly : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // No defaultValue, so this fails on a row that names a Unit instead of turning its null into 0.
            migrationBuilder.DropIndex(
                name: "UX_PlayerSpottedForce_Player_Command",
                schema: "game",
                table: "PlayerSpottedForce");

            migrationBuilder.DropIndex(
                name: "UX_PlayerSpottedForce_Player_Unit",
                schema: "game",
                table: "PlayerSpottedForce");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PlayerSpottedForce_OneSubject",
                schema: "game",
                table: "PlayerSpottedForce");

            migrationBuilder.DropColumn(
                name: "UnitInstanceId",
                schema: "game",
                table: "PlayerSpottedForce");

            migrationBuilder.AlterColumn<int>(
                name: "CommandId",
                schema: "game",
                table: "PlayerSpottedForce",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "UX_PlayerSpottedForce_Player_Command",
                schema: "game",
                table: "PlayerSpottedForce",
                columns: new[] { "PlayerId", "CommandId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_PlayerSpottedForce_Player_Command",
                schema: "game",
                table: "PlayerSpottedForce");

            migrationBuilder.AlterColumn<int>(
                name: "CommandId",
                schema: "game",
                table: "PlayerSpottedForce",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<int>(
                name: "UnitInstanceId",
                schema: "game",
                table: "PlayerSpottedForce",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "UX_PlayerSpottedForce_Player_Command",
                schema: "game",
                table: "PlayerSpottedForce",
                columns: new[] { "PlayerId", "CommandId" },
                unique: true,
                filter: "[CommandId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_PlayerSpottedForce_Player_Unit",
                schema: "game",
                table: "PlayerSpottedForce",
                columns: new[] { "PlayerId", "UnitInstanceId" },
                unique: true,
                filter: "[UnitInstanceId] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PlayerSpottedForce_OneSubject",
                schema: "game",
                table: "PlayerSpottedForce",
                sql: "([UnitInstanceId] IS NOT NULL AND [CommandId] IS NULL) OR ([UnitInstanceId] IS NULL AND [CommandId] IS NOT NULL)");
        }
    }
}
