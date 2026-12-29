using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class RS140_GoldenAge : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PlayerMilestone",
                schema: "game",
                columns: table => new
                {
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    MilestoneType = table.Column<int>(type: "int", nullable: false),
                    ReachedOnRound = table.Column<int>(type: "int", nullable: false),
                    SettlementId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerMilestone", x => new { x.PlayerId, x.MilestoneType });
                    table.ForeignKey(
                        name: "FK_PlayerMilestone_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerMilestone_Settlements_SettlementId",
                        column: x => x.SettlementId,
                        principalSchema: "settlement",
                        principalTable: "Settlements",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "SettlementPopulationChange",
                schema: "settlement",
                columns: table => new
                {
                    SettlementId = table.Column<int>(type: "int", nullable: false),
                    RoundNumber = table.Column<int>(type: "int", nullable: false),
                    Births = table.Column<int>(type: "int", nullable: false),
                    Arrivals = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SettlementPopulationChange", x => new { x.SettlementId, x.RoundNumber });
                    table.ForeignKey(
                        name: "FK_SettlementPopulationChange_Settlements_SettlementId",
                        column: x => x.SettlementId,
                        principalSchema: "settlement",
                        principalTable: "Settlements",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlayerMilestone_Settlement",
                schema: "game",
                table: "PlayerMilestone",
                column: "SettlementId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlayerMilestone",
                schema: "game");

            migrationBuilder.DropTable(
                name: "SettlementPopulationChange",
                schema: "settlement");
        }
    }
}
