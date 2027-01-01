using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class CM101_MapResourceFoundNotification : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_PlayerNotification_Game_Player_Round_Type_Subject",
                schema: "game",
                table: "PlayerNotification");

            migrationBuilder.CreateIndex(
                name: "UX_PlayerNotification_Game_Player_Round_Type_Subject",
                schema: "game",
                table: "PlayerNotification",
                columns: new[] { "GameId", "PlayerId", "RoundNumber", "NotificationType", "SubjectType", "SubjectId", "CampaignMapTileId" },
                unique: true,
                filter: "[SubjectId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_PlayerNotification_Game_Player_Round_Type_Subject",
                schema: "game",
                table: "PlayerNotification");

            migrationBuilder.CreateIndex(
                name: "UX_PlayerNotification_Game_Player_Round_Type_Subject",
                schema: "game",
                table: "PlayerNotification",
                columns: new[] { "GameId", "PlayerId", "RoundNumber", "NotificationType", "SubjectType", "SubjectId" },
                unique: true,
                filter: "[SubjectId] IS NOT NULL");
        }
    }
}
