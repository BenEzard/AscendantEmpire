using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <summary>
    /// Adds each biome's <c>LabourRequirement</c> and the <c>game.PlayerLabourModifier</c> table that lowers it.
    /// </summary>
    /// <remarks>
    /// The existing biomes take the figures <c>BiomeSeedData</c> seeds, so a database that is not reseeded still works its tiles sensibly. A missing biome row
    /// simply updates nothing.
    /// </remarks>
    public partial class RS72_SettlementLabour : Migration
    {
        /// <summary>
        /// Each biome, by <c>BiomeTypeId</c>, with its seeded labour requirement.
        /// </summary>
        private static readonly (int BiomeTypeId, int LabourRequirement)[] _BIOME_VALUES =
        [
            (0, 40), // Unknown
            (1, 30), // Coastal
            (2, 40), // Ocean
            (3, 20), // Desert
            (4, 30), // Arid
            (5, 20), // Ice
            (6, 30), // Tundra
            (7, 40), // Grassland
            (8, 50), // Forest
            (9, 60), // Jungle
            (10, 45), // Woodland
            (11, 40), // Void
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LabourRequirement",
                schema: "map",
                table: "CampaignBiomes",
                type: "int",
                nullable: false,
                defaultValue: 40);

            foreach ((int biomeTypeId, int labourRequirement) in _BIOME_VALUES)
            {
                migrationBuilder.UpdateData(
                    schema: "map",
                    table: "CampaignBiomes",
                    keyColumn: "BiomeTypeId",
                    keyValue: biomeTypeId,
                    column: "LabourRequirement",
                    value: labourRequirement);
            }

            migrationBuilder.CreateTable(
                name: "PlayerLabourModifier",
                schema: "game",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    SourceType = table.Column<int>(type: "int", nullable: false),
                    SourceId = table.Column<int>(type: "int", nullable: false),
                    BiomeTypeId = table.Column<int>(type: "int", nullable: true),
                    FlatValue = table.Column<long>(type: "bigint", nullable: false),
                    PercentValue = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerLabourModifier", x => x.Id);
                    table.CheckConstraint("CK_PlayerLabourModifier_HasValue", "[FlatValue] <> 0 OR [PercentValue] <> 0");
                    table.ForeignKey(
                        name: "FK_PlayerLabourModifier_CampaignBiome_BiomeTypeId",
                        column: x => x.BiomeTypeId,
                        principalSchema: "map",
                        principalTable: "CampaignBiomes",
                        principalColumn: "BiomeTypeId");
                    table.ForeignKey(
                        name: "FK_PlayerLabourModifier_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerLabourModifier_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlayerLabourModifier_BiomeTypeId",
                schema: "game",
                table: "PlayerLabourModifier",
                column: "BiomeTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerLabourModifier_GameId",
                schema: "game",
                table: "PlayerLabourModifier",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "UX_PlayerLabourModifier_Player_Source_Biome",
                schema: "game",
                table: "PlayerLabourModifier",
                columns: new[] { "PlayerId", "SourceType", "SourceId", "BiomeTypeId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlayerLabourModifier",
                schema: "game");

            migrationBuilder.DropColumn(
                name: "LabourRequirement",
                schema: "map",
                table: "CampaignBiomes");
        }
    }
}
