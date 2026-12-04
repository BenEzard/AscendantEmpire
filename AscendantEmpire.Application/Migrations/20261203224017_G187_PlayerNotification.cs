using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class G187_PlayerNotification : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PlayerNotification",
                schema: "game",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    RoundNumber = table.Column<int>(type: "int", nullable: false),
                    NotificationType = table.Column<int>(type: "int", nullable: false),
                    SubjectType = table.Column<int>(type: "int", nullable: true),
                    SubjectId = table.Column<int>(type: "int", nullable: true),
                    CampaignMapTileId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerNotification", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlayerNotification_CampaignMap_CampaignMapTileId",
                        column: x => x.CampaignMapTileId,
                        principalSchema: "game",
                        principalTable: "CampaignMap",
                        principalColumn: "CampaignMapId");
                    table.ForeignKey(
                        name: "FK_PlayerNotification_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerNotification_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlayerNotification_CampaignMapTileId",
                schema: "game",
                table: "PlayerNotification",
                column: "CampaignMapTileId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerNotification_Game_Player_Round",
                schema: "game",
                table: "PlayerNotification",
                columns: new[] { "GameId", "PlayerId", "RoundNumber" });

            migrationBuilder.CreateIndex(
                name: "IX_PlayerNotification_PlayerId",
                schema: "game",
                table: "PlayerNotification",
                column: "PlayerId");

            migrationBuilder.CreateIndex(
                name: "UX_PlayerNotification_Game_Player_Round_Type_Subject",
                schema: "game",
                table: "PlayerNotification",
                columns: new[] { "GameId", "PlayerId", "RoundNumber", "NotificationType", "SubjectId" },
                unique: true,
                filter: "[SubjectId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlayerNotification",
                schema: "game");
        }
    }
}
