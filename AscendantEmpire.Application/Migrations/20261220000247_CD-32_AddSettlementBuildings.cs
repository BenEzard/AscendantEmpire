using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class CD32_AddSettlementBuildings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SettlementBuilding",
                schema: "settlement",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SettlementId = table.Column<int>(type: "int", nullable: false),
                    BuildingId = table.Column<int>(type: "int", nullable: false),
                    BuildPointsProgress = table.Column<long>(type: "bigint", nullable: false),
                    HitPoints = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SettlementBuilding", x => x.Id);
                    table.CheckConstraint("CK_SettlementBuilding_BuildPointsProgress", "[BuildPointsProgress] >= 0");
                    table.CheckConstraint("CK_SettlementBuilding_HitPoints", "[HitPoints] >= 0");
                    table.ForeignKey(
                        name: "FK_SettlementBuilding_Building_BuildingId",
                        column: x => x.BuildingId,
                        principalSchema: "settlement",
                        principalTable: "Building",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_SettlementBuilding_Settlements_SettlementId",
                        column: x => x.SettlementId,
                        principalSchema: "settlement",
                        principalTable: "Settlements",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_SettlementBuilding_Building",
                schema: "settlement",
                table: "SettlementBuilding",
                column: "BuildingId");

            migrationBuilder.CreateIndex(
                name: "IX_SettlementBuilding_Settlement_Building",
                schema: "settlement",
                table: "SettlementBuilding",
                columns: new[] { "SettlementId", "BuildingId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SettlementBuilding",
                schema: "settlement");
        }
    }
}
