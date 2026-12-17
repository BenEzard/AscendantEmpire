using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class RS44_AddPopulationSegment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Population",
                schema: "settlement",
                table: "Settlements");

            migrationBuilder.AddColumn<int>(
                name: "ControlledSinceRound",
                schema: "units",
                table: "UnitInstances",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "NationalityPlayerId",
                schema: "units",
                table: "UnitInstances",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "PopulationAssetId",
                schema: "units",
                table: "UnitInstances",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "PopulationSegment",
                schema: "assets",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AssetBankId = table.Column<int>(type: "int", nullable: false),
                    AssetId = table.Column<int>(type: "int", nullable: false),
                    NationalityPlayerId = table.Column<int>(type: "int", nullable: false),
                    ControlledSinceRound = table.Column<int>(type: "int", nullable: true),
                    HealthyCount = table.Column<int>(type: "int", nullable: false),
                    SickCount = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PopulationSegment", x => x.Id);
                    table.CheckConstraint("CK_PopulationSegment_CountsNonNegative", "[HealthyCount] >= 0 AND [SickCount] >= 0");
                    table.ForeignKey(
                        name: "FK_PopulationSegment_AssetBank_AssetBankId",
                        column: x => x.AssetBankId,
                        principalSchema: "assets",
                        principalTable: "AssetBank",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PopulationSegment_Asset_AssetId",
                        column: x => x.AssetId,
                        principalSchema: "assets",
                        principalTable: "Asset",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PopulationSegment_Player_NationalityPlayerId",
                        column: x => x.NationalityPlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_UnitInstances_NationalityPlayerId",
                schema: "units",
                table: "UnitInstances",
                column: "NationalityPlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_UnitInstances_PopulationAssetId",
                schema: "units",
                table: "UnitInstances",
                column: "PopulationAssetId");

            migrationBuilder.CreateIndex(
                name: "IX_PopulationSegment_AssetId",
                schema: "assets",
                table: "PopulationSegment",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_PopulationSegment_NationalityPlayerId",
                schema: "assets",
                table: "PopulationSegment",
                column: "NationalityPlayerId");

            migrationBuilder.CreateIndex(
                name: "UX_PopulationSegment_Group",
                schema: "assets",
                table: "PopulationSegment",
                columns: new[] { "AssetBankId", "AssetId", "NationalityPlayerId", "ControlledSinceRound" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_UnitInstances_Asset_PopulationAssetId",
                schema: "units",
                table: "UnitInstances",
                column: "PopulationAssetId",
                principalSchema: "assets",
                principalTable: "Asset",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_UnitInstances_Player_NationalityPlayerId",
                schema: "units",
                table: "UnitInstances",
                column: "NationalityPlayerId",
                principalSchema: "game",
                principalTable: "Player",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_UnitInstances_Asset_PopulationAssetId",
                schema: "units",
                table: "UnitInstances");

            migrationBuilder.DropForeignKey(
                name: "FK_UnitInstances_Player_NationalityPlayerId",
                schema: "units",
                table: "UnitInstances");

            migrationBuilder.DropTable(
                name: "PopulationSegment",
                schema: "assets");

            migrationBuilder.DropIndex(
                name: "IX_UnitInstances_NationalityPlayerId",
                schema: "units",
                table: "UnitInstances");

            migrationBuilder.DropIndex(
                name: "IX_UnitInstances_PopulationAssetId",
                schema: "units",
                table: "UnitInstances");

            migrationBuilder.DropColumn(
                name: "ControlledSinceRound",
                schema: "units",
                table: "UnitInstances");

            migrationBuilder.DropColumn(
                name: "NationalityPlayerId",
                schema: "units",
                table: "UnitInstances");

            migrationBuilder.DropColumn(
                name: "PopulationAssetId",
                schema: "units",
                table: "UnitInstances");

            migrationBuilder.AddColumn<int>(
                name: "Population",
                schema: "settlement",
                table: "Settlements",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }
    }
}
