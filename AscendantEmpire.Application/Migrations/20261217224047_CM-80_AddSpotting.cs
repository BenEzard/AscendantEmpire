using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class CM80_AddSpotting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "CampaignMovementAtTurnStart",
                schema: "units",
                table: "UnitInstances",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateTable(
                name: "PlayerSpottedForce",
                schema: "game",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    UnitInstanceId = table.Column<int>(type: "int", nullable: true),
                    CommandId = table.Column<int>(type: "int", nullable: true),
                    SpottedAtRound = table.Column<int>(type: "int", nullable: false),
                    SpottedOnPlayerTurnId = table.Column<int>(type: "int", nullable: true),
                    SpottedAtTurnSequence = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerSpottedForce", x => x.Id);
                    table.CheckConstraint("CK_PlayerSpottedForce_OneSubject", "([UnitInstanceId] IS NOT NULL AND [CommandId] IS NULL) OR ([UnitInstanceId] IS NULL AND [CommandId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_PlayerSpottedForce_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerSpottedForce_PlayerTurn_SpottedOnPlayerTurnId",
                        column: x => x.SpottedOnPlayerTurnId,
                        principalSchema: "turns",
                        principalTable: "PlayerTurn",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerSpottedForce_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlayerSpottedForce_Game_Player",
                schema: "game",
                table: "PlayerSpottedForce",
                columns: new[] { "GameId", "PlayerId" });

            migrationBuilder.CreateIndex(
                name: "IX_PlayerSpottedForce_SpottedOnPlayerTurnId",
                schema: "game",
                table: "PlayerSpottedForce",
                column: "SpottedOnPlayerTurnId");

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
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlayerSpottedForce",
                schema: "game");

            migrationBuilder.DropColumn(
                name: "CampaignMovementAtTurnStart",
                schema: "units",
                table: "UnitInstances");
        }
    }
}
