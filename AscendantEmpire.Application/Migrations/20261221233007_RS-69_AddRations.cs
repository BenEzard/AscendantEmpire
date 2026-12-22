using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class RS69_AddRations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PlayerEdicts",
                schema: "game",
                columns: table => new
                {
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    ForceRation = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerEdicts", x => x.PlayerId);
                    table.CheckConstraint("CK_PlayerEdicts_ForceRation", "[ForceRation] IN (25, 50, 75, 100, 125)");
                    table.ForeignKey(
                        name: "FK_PlayerEdicts_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerPopulationRation",
                schema: "assets",
                columns: table => new
                {
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    AssetId = table.Column<int>(type: "int", nullable: false),
                    NationalityPlayerId = table.Column<int>(type: "int", nullable: false),
                    Ration = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerPopulationRation", x => new { x.PlayerId, x.AssetId, x.NationalityPlayerId });
                    table.CheckConstraint("CK_PlayerPopulationRation_Ration", "[Ration] IN (25, 50, 75, 100, 125)");
                    table.ForeignKey(
                        name: "FK_PlayerPopulationRation_Asset_AssetId",
                        column: x => x.AssetId,
                        principalSchema: "assets",
                        principalTable: "Asset",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerPopulationRation_Player_NationalityPlayerId",
                        column: x => x.NationalityPlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerPopulationRation_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlayerPopulationRation_AssetId",
                schema: "assets",
                table: "PlayerPopulationRation",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerPopulationRation_NationalityPlayerId",
                schema: "assets",
                table: "PlayerPopulationRation",
                column: "NationalityPlayerId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlayerEdicts",
                schema: "game");

            migrationBuilder.DropTable(
                name: "PlayerPopulationRation",
                schema: "assets");
        }
    }
}
