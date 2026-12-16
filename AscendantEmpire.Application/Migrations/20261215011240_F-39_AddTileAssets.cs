using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class F39_AddTileAssets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PlayerKnownTileAsset",
                schema: "game",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    CampaignMapId = table.Column<int>(type: "int", nullable: false),
                    AssetId = table.Column<int>(type: "int", nullable: false),
                    Quantity = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerKnownTileAsset", x => x.Id);
                    table.CheckConstraint("CK_PlayerKnownTileAsset_QuantityWholePositive", "[Quantity] > 0 AND [Quantity] % 1000 = 0");
                    table.ForeignKey(
                        name: "FK_PlayerKnownTileAsset_Asset_AssetId",
                        column: x => x.AssetId,
                        principalSchema: "assets",
                        principalTable: "Asset",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerKnownTileAsset_CampaignMap_CampaignMapId",
                        column: x => x.CampaignMapId,
                        principalSchema: "game",
                        principalTable: "CampaignMap",
                        principalColumn: "CampaignMapId");
                    table.ForeignKey(
                        name: "FK_PlayerKnownTileAsset_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerKnownTileAsset_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TileAsset",
                schema: "game",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    CampaignMapId = table.Column<int>(type: "int", nullable: false),
                    AssetId = table.Column<int>(type: "int", nullable: false),
                    Quantity = table.Column<long>(type: "bigint", nullable: false),
                    DroppedOnRound = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TileAsset", x => x.Id);
                    table.CheckConstraint("CK_TileAsset_QuantityWholePositive", "[Quantity] > 0 AND [Quantity] % 1000 = 0");
                    table.ForeignKey(
                        name: "FK_TileAsset_Asset_AssetId",
                        column: x => x.AssetId,
                        principalSchema: "assets",
                        principalTable: "Asset",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TileAsset_CampaignMap_CampaignMapId",
                        column: x => x.CampaignMapId,
                        principalSchema: "game",
                        principalTable: "CampaignMap",
                        principalColumn: "CampaignMapId");
                    table.ForeignKey(
                        name: "FK_TileAsset_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlayerKnownTileAsset_AssetId",
                schema: "game",
                table: "PlayerKnownTileAsset",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerKnownTileAsset_CampaignMapId",
                schema: "game",
                table: "PlayerKnownTileAsset",
                column: "CampaignMapId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerKnownTileAsset_GameId",
                schema: "game",
                table: "PlayerKnownTileAsset",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "UX_PlayerKnownTileAsset_Player_Tile_Asset",
                schema: "game",
                table: "PlayerKnownTileAsset",
                columns: new[] { "PlayerId", "CampaignMapId", "AssetId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TileAsset_AssetId",
                schema: "game",
                table: "TileAsset",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_TileAsset_GameId",
                schema: "game",
                table: "TileAsset",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "UX_TileAsset_Tile_Asset",
                schema: "game",
                table: "TileAsset",
                columns: new[] { "CampaignMapId", "AssetId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlayerKnownTileAsset",
                schema: "game");

            migrationBuilder.DropTable(
                name: "TileAsset",
                schema: "game");
        }
    }
}
