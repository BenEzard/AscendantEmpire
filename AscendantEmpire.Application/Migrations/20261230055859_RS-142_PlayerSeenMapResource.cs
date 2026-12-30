using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class RS142_PlayerSeenMapResource : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PlayerSeenMapResource",
                schema: "game",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    CampaignMapId = table.Column<int>(type: "int", nullable: false),
                    Slot = table.Column<byte>(type: "tinyint", nullable: false),
                    MapResourceTypeId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerSeenMapResource", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlayerSeenMapResource_CampaignMap_CampaignMapId",
                        column: x => x.CampaignMapId,
                        principalSchema: "game",
                        principalTable: "CampaignMap",
                        principalColumn: "CampaignMapId");
                    table.ForeignKey(
                        name: "FK_PlayerSeenMapResource_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerSeenMapResource_MapResourceType_MapResourceTypeId",
                        column: x => x.MapResourceTypeId,
                        principalSchema: "map",
                        principalTable: "MapResourceType",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerSeenMapResource_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlayerSeenMapResource_CampaignMapId",
                schema: "game",
                table: "PlayerSeenMapResource",
                column: "CampaignMapId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerSeenMapResource_GameId",
                schema: "game",
                table: "PlayerSeenMapResource",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerSeenMapResource_MapResourceTypeId",
                schema: "game",
                table: "PlayerSeenMapResource",
                column: "MapResourceTypeId");

            migrationBuilder.CreateIndex(
                name: "UX_PlayerSeenMapResource_Player_Tile_Slot",
                schema: "game",
                table: "PlayerSeenMapResource",
                columns: new[] { "PlayerId", "CampaignMapId", "Slot" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlayerSeenMapResource",
                schema: "game");
        }
    }
}
