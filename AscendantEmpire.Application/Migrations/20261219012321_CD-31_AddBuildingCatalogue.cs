using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class CD31_AddBuildingCatalogue : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Building",
                schema: "settlement",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ImagePath = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    MinSettlementTier = table.Column<int>(type: "int", nullable: false),
                    MaxSettlementTier = table.Column<int>(type: "int", nullable: true),
                    UpgradesFromBuildingId = table.Column<int>(type: "int", nullable: true),
                    Footprint = table.Column<int>(type: "int", nullable: false),
                    CoExistInSettlement = table.Column<int>(type: "int", nullable: true),
                    CoExistInEmpire = table.Column<int>(type: "int", nullable: true),
                    BuildPointsRequired = table.Column<long>(type: "bigint", nullable: false),
                    MaxHitPoints = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Building", x => x.Id);
                    table.CheckConstraint("CK_Building_BuildPointsRequired", "[BuildPointsRequired] >= 0");
                    table.CheckConstraint("CK_Building_CoExist", "([CoExistInSettlement] IS NULL OR [CoExistInSettlement] >= 1) AND ([CoExistInEmpire] IS NULL OR [CoExistInEmpire] >= 1)");
                    table.CheckConstraint("CK_Building_Footprint", "[Footprint] >= 0");
                    table.CheckConstraint("CK_Building_MaxHitPoints", "[MaxHitPoints] > 0");
                    table.CheckConstraint("CK_Building_TierRange", "[MaxSettlementTier] IS NULL OR [MaxSettlementTier] >= [MinSettlementTier]");
                    table.ForeignKey(
                        name: "FK_Building_Building_UpgradesFromBuildingId",
                        column: x => x.UpgradesFromBuildingId,
                        principalSchema: "settlement",
                        principalTable: "Building",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "BuildingStorageGrant",
                schema: "settlement",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BuildingId = table.Column<int>(type: "int", nullable: false),
                    StorageClassId = table.Column<int>(type: "int", nullable: true),
                    Capacity = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BuildingStorageGrant", x => x.Id);
                    table.CheckConstraint("CK_BuildingStorageGrant_Capacity", "[Capacity] > 0");
                    table.ForeignKey(
                        name: "FK_BuildingStorageGrant_Building_BuildingId",
                        column: x => x.BuildingId,
                        principalSchema: "settlement",
                        principalTable: "Building",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_BuildingStorageGrant_StorageClass_StorageClassId",
                        column: x => x.StorageClassId,
                        principalSchema: "assets",
                        principalTable: "StorageClass",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerUnlockedBuilding",
                schema: "settlement",
                columns: table => new
                {
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    BuildingId = table.Column<int>(type: "int", nullable: false),
                    UnlockedOnRound = table.Column<int>(type: "int", nullable: false),
                    ObsoleteOnRound = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerUnlockedBuilding", x => new { x.PlayerId, x.BuildingId });
                    table.ForeignKey(
                        name: "FK_PlayerUnlockedBuilding_Building_BuildingId",
                        column: x => x.BuildingId,
                        principalSchema: "settlement",
                        principalTable: "Building",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerUnlockedBuilding_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Building_UpgradesFromBuildingId",
                schema: "settlement",
                table: "Building",
                column: "UpgradesFromBuildingId");

            migrationBuilder.CreateIndex(
                name: "UX_Building_Code",
                schema: "settlement",
                table: "Building",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BuildingStorageGrant_StorageClassId",
                schema: "settlement",
                table: "BuildingStorageGrant",
                column: "StorageClassId");

            migrationBuilder.CreateIndex(
                name: "UX_BuildingStorageGrant_Building_StorageClass",
                schema: "settlement",
                table: "BuildingStorageGrant",
                columns: new[] { "BuildingId", "StorageClassId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlayerUnlockedBuilding_Building",
                schema: "settlement",
                table: "PlayerUnlockedBuilding",
                column: "BuildingId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BuildingStorageGrant",
                schema: "settlement");

            migrationBuilder.DropTable(
                name: "PlayerUnlockedBuilding",
                schema: "settlement");

            migrationBuilder.DropTable(
                name: "Building",
                schema: "settlement");
        }
    }
}
