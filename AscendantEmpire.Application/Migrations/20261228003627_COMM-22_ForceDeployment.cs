using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class COMM22_ForceDeployment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BattleId",
                schema: "units",
                table: "UnitInstances",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DeploymentArea",
                schema: "units",
                table: "UnitInstances",
                type: "int",
                nullable: true);

            // Forces already standing on a battle map stay deployed in the Battle under way on their campaign tile.
            migrationBuilder.Sql("""
                UPDATE unit
                SET BattleId = battle.Id
                FROM units.UnitInstances AS unit
                INNER JOIN battle.Battle AS battle ON battle.GameId = unit.GameId AND battle.CampaignMapTileId = unit.CampaignMapTileId
                WHERE unit.BattleMapTileId IS NOT NULL AND battle.ConcludedAtRoundNumber IS NULL;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_UnitInstances_BattleId",
                schema: "units",
                table: "UnitInstances",
                column: "BattleId",
                filter: "[BattleId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_UnitInstances_Battle_BattleId",
                schema: "units",
                table: "UnitInstances",
                column: "BattleId",
                principalSchema: "battle",
                principalTable: "Battle",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_UnitInstances_Battle_BattleId",
                schema: "units",
                table: "UnitInstances");

            migrationBuilder.DropIndex(
                name: "IX_UnitInstances_BattleId",
                schema: "units",
                table: "UnitInstances");

            migrationBuilder.DropColumn(
                name: "BattleId",
                schema: "units",
                table: "UnitInstances");

            migrationBuilder.DropColumn(
                name: "DeploymentArea",
                schema: "units",
                table: "UnitInstances");
        }
    }
}
