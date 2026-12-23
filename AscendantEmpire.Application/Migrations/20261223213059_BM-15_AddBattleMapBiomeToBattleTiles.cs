using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class BM15_AddBattleMapBiomeToBattleTiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BattleMapBiomeTypeId",
                schema: "game",
                table: "PlayerBattleMap",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "BattleMapBiomeTypeId",
                schema: "battle",
                table: "BattleMap",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_PlayerBattleMap_BattleMapBiomeTypeId",
                schema: "game",
                table: "PlayerBattleMap",
                column: "BattleMapBiomeTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_BattleMap_BattleMapBiomeTypeId",
                schema: "battle",
                table: "BattleMap",
                column: "BattleMapBiomeTypeId");

            // Plain battle-map biomes share their campaign biome's number, so existing tiles take the plain row of what they already are.
            migrationBuilder.Sql("UPDATE [battle].[BattleMap] SET [BattleMapBiomeTypeId] = [BiomeTypeId];");
            migrationBuilder.Sql("UPDATE [game].[PlayerBattleMap] SET [BattleMapBiomeTypeId] = [BiomeTypeId];");

            migrationBuilder.AddForeignKey(
                name: "FK_BattleMap_BattleMapBiomes_BattleMapBiomeTypeId",
                schema: "battle",
                table: "BattleMap",
                column: "BattleMapBiomeTypeId",
                principalSchema: "map",
                principalTable: "BattleMapBiomes",
                principalColumn: "BattleMapBiomeTypeId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PlayerBattleMap_BattleMapBiome_BattleMapBiomeTypeId",
                schema: "game",
                table: "PlayerBattleMap",
                column: "BattleMapBiomeTypeId",
                principalSchema: "map",
                principalTable: "BattleMapBiomes",
                principalColumn: "BattleMapBiomeTypeId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BattleMap_BattleMapBiomes_BattleMapBiomeTypeId",
                schema: "battle",
                table: "BattleMap");

            migrationBuilder.DropForeignKey(
                name: "FK_PlayerBattleMap_BattleMapBiome_BattleMapBiomeTypeId",
                schema: "game",
                table: "PlayerBattleMap");

            migrationBuilder.DropIndex(
                name: "IX_PlayerBattleMap_BattleMapBiomeTypeId",
                schema: "game",
                table: "PlayerBattleMap");

            migrationBuilder.DropIndex(
                name: "IX_BattleMap_BattleMapBiomeTypeId",
                schema: "battle",
                table: "BattleMap");

            migrationBuilder.DropColumn(
                name: "BattleMapBiomeTypeId",
                schema: "game",
                table: "PlayerBattleMap");

            migrationBuilder.DropColumn(
                name: "BattleMapBiomeTypeId",
                schema: "battle",
                table: "BattleMap");
        }
    }
}
