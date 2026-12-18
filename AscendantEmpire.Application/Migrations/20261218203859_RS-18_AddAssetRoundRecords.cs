using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class RS18_AddAssetRoundRecords : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PlayerAssetProduction",
                schema: "assets",
                columns: table => new
                {
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    RoundNumber = table.Column<int>(type: "int", nullable: false),
                    AssetId = table.Column<int>(type: "int", nullable: false),
                    SettlementId = table.Column<int>(type: "int", nullable: false),
                    ProducedQuantity = table.Column<long>(type: "bigint", nullable: false),
                    LostQuantity = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerAssetProduction", x => new { x.PlayerId, x.RoundNumber, x.AssetId, x.SettlementId });
                    table.ForeignKey(
                        name: "FK_PlayerAssetProduction_Asset_AssetId",
                        column: x => x.AssetId,
                        principalSchema: "assets",
                        principalTable: "Asset",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerAssetProduction_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerAssetProduction_Settlements_SettlementId",
                        column: x => x.SettlementId,
                        principalSchema: "settlement",
                        principalTable: "Settlements",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerAssetRoundTotal",
                schema: "assets",
                columns: table => new
                {
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    RoundNumber = table.Column<int>(type: "int", nullable: false),
                    AssetId = table.Column<int>(type: "int", nullable: false),
                    GrandTotalQuantity = table.Column<long>(type: "bigint", nullable: false),
                    TotalWithoutReservesQuantity = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerAssetRoundTotal", x => new { x.PlayerId, x.RoundNumber, x.AssetId });
                    table.ForeignKey(
                        name: "FK_PlayerAssetRoundTotal_Asset_AssetId",
                        column: x => x.AssetId,
                        principalSchema: "assets",
                        principalTable: "Asset",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerAssetRoundTotal_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerAssetUsage",
                schema: "assets",
                columns: table => new
                {
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    RoundNumber = table.Column<int>(type: "int", nullable: false),
                    AssetId = table.Column<int>(type: "int", nullable: false),
                    UsedQuantity = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerAssetUsage", x => new { x.PlayerId, x.RoundNumber, x.AssetId });
                    table.ForeignKey(
                        name: "FK_PlayerAssetUsage_Asset_AssetId",
                        column: x => x.AssetId,
                        principalSchema: "assets",
                        principalTable: "Asset",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerAssetUsage_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlayerAssetProduction_Asset",
                schema: "assets",
                table: "PlayerAssetProduction",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerAssetProduction_Settlement",
                schema: "assets",
                table: "PlayerAssetProduction",
                column: "SettlementId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerAssetRoundTotal_Asset",
                schema: "assets",
                table: "PlayerAssetRoundTotal",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerAssetUsage_Asset",
                schema: "assets",
                table: "PlayerAssetUsage",
                column: "AssetId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlayerAssetProduction",
                schema: "assets");

            migrationBuilder.DropTable(
                name: "PlayerAssetRoundTotal",
                schema: "assets");

            migrationBuilder.DropTable(
                name: "PlayerAssetUsage",
                schema: "assets");
        }
    }
}
