using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class CD29_AddSettlementExpansionTiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SettlementExpansionTiles",
                schema: "settlement",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SettlementId = table.Column<int>(type: "int", nullable: false),
                    CampaignMapId = table.Column<int>(type: "int", nullable: false),
                    ExpansionOrder = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SettlementExpansionTiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SettlementExpansionTiles_CampaignMap_CampaignMapId",
                        column: x => x.CampaignMapId,
                        principalSchema: "game",
                        principalTable: "CampaignMap",
                        principalColumn: "CampaignMapId");
                    table.ForeignKey(
                        name: "FK_SettlementExpansionTiles_Settlements_SettlementId",
                        column: x => x.SettlementId,
                        principalSchema: "settlement",
                        principalTable: "Settlements",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_SettlementExpansionTiles_CampaignMapId",
                schema: "settlement",
                table: "SettlementExpansionTiles",
                column: "CampaignMapId");

            migrationBuilder.CreateIndex(
                name: "UX_SettlementExpansionTile_Settlement_Order",
                schema: "settlement",
                table: "SettlementExpansionTiles",
                columns: new[] { "SettlementId", "ExpansionOrder" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_SettlementExpansionTile_Settlement_Tile",
                schema: "settlement",
                table: "SettlementExpansionTiles",
                columns: new[] { "SettlementId", "CampaignMapId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SettlementExpansionTiles",
                schema: "settlement");
        }
    }
}
