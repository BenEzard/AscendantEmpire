using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class D1_AddPlayerRelationship : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AnsweredAtRound",
                schema: "game",
                table: "PlayerSpottedForce",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PlayerRelationship",
                schema: "game",
                columns: table => new
                {
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    OtherPlayerId = table.Column<int>(type: "int", nullable: false),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    FirstContactRound = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerRelationship", x => new { x.PlayerId, x.OtherPlayerId });
                    table.ForeignKey(
                        name: "FK_PlayerRelationship_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerRelationship_Player_OtherPlayerId",
                        column: x => x.OtherPlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerRelationship_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlayerRelationship_Game",
                schema: "game",
                table: "PlayerRelationship",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerRelationship_OtherPlayerId",
                schema: "game",
                table: "PlayerRelationship",
                column: "OtherPlayerId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlayerRelationship",
                schema: "game");

            migrationBuilder.DropColumn(
                name: "AnsweredAtRound",
                schema: "game",
                table: "PlayerSpottedForce");
        }
    }
}
