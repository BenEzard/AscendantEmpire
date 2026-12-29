using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class COMM12_BattleMovementHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BattleMovementHistory",
                schema: "battle",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    BattleId = table.Column<int>(type: "int", nullable: false),
                    BattleUnitId = table.Column<int>(type: "int", nullable: false),
                    UnitInstanceId = table.Column<int>(type: "int", nullable: false),
                    CommandId = table.Column<int>(type: "int", nullable: true),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    UnitTemplateId = table.Column<int>(type: "int", nullable: false),
                    FromBattleMapTileId = table.Column<int>(type: "int", nullable: false),
                    ToBattleMapTileId = table.Column<int>(type: "int", nullable: false),
                    PlayerTurnId = table.Column<int>(type: "int", nullable: false),
                    TurnSequence = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BattleMovementHistory", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BattleMovementHistory_BattleMap_FromBattleMapTileId",
                        column: x => x.FromBattleMapTileId,
                        principalSchema: "battle",
                        principalTable: "BattleMap",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_BattleMovementHistory_BattleMap_ToBattleMapTileId",
                        column: x => x.ToBattleMapTileId,
                        principalSchema: "battle",
                        principalTable: "BattleMap",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_BattleMovementHistory_Battle_BattleId",
                        column: x => x.BattleId,
                        principalSchema: "battle",
                        principalTable: "Battle",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_BattleMovementHistory_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_BattleMovementHistory_PlayerTurn_PlayerTurnId",
                        column: x => x.PlayerTurnId,
                        principalSchema: "turns",
                        principalTable: "PlayerTurn",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_BattleMovementHistory_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_BattleMovementHistory_UnitTemplate_UnitTemplateId",
                        column: x => x.UnitTemplateId,
                        principalSchema: "unitdesigns",
                        principalTable: "UnitTemplate",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "BattleMovementWitness",
                schema: "battle",
                columns: table => new
                {
                    PlayerTurnId = table.Column<int>(type: "int", nullable: false),
                    TurnSequence = table.Column<int>(type: "int", nullable: false),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    SawFrom = table.Column<bool>(type: "bit", nullable: false),
                    SawTo = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BattleMovementWitness", x => new { x.PlayerTurnId, x.TurnSequence, x.PlayerId });
                    table.CheckConstraint("CK_BattleMovementWitness_SawEitherEnd", "[SawFrom] = 1 OR [SawTo] = 1");
                    table.ForeignKey(
                        name: "FK_BattleMovementWitness_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_BattleMovementWitness_PlayerTurn_PlayerTurnId",
                        column: x => x.PlayerTurnId,
                        principalSchema: "turns",
                        principalTable: "PlayerTurn",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_BattleMovementWitness_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_BattleMovementHistory_Battle_Turn_Sequence",
                schema: "battle",
                table: "BattleMovementHistory",
                columns: new[] { "BattleId", "PlayerTurnId", "TurnSequence" });

            migrationBuilder.CreateIndex(
                name: "IX_BattleMovementHistory_FromBattleMapTileId",
                schema: "battle",
                table: "BattleMovementHistory",
                column: "FromBattleMapTileId");

            migrationBuilder.CreateIndex(
                name: "IX_BattleMovementHistory_GameId",
                schema: "battle",
                table: "BattleMovementHistory",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_BattleMovementHistory_PlayerId",
                schema: "battle",
                table: "BattleMovementHistory",
                column: "PlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_BattleMovementHistory_PlayerTurnId",
                schema: "battle",
                table: "BattleMovementHistory",
                column: "PlayerTurnId");

            migrationBuilder.CreateIndex(
                name: "IX_BattleMovementHistory_ToBattleMapTileId",
                schema: "battle",
                table: "BattleMovementHistory",
                column: "ToBattleMapTileId");

            migrationBuilder.CreateIndex(
                name: "IX_BattleMovementHistory_UnitTemplateId",
                schema: "battle",
                table: "BattleMovementHistory",
                column: "UnitTemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_BattleMovementWitness_GameId",
                schema: "battle",
                table: "BattleMovementWitness",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_BattleMovementWitness_PlayerId",
                schema: "battle",
                table: "BattleMovementWitness",
                column: "PlayerId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BattleMovementHistory",
                schema: "battle");

            migrationBuilder.DropTable(
                name: "BattleMovementWitness",
                schema: "battle");
        }
    }
}
