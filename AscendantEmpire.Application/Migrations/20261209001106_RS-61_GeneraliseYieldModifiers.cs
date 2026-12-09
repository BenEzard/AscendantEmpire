using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <summary>
    /// Renames the sustenance modifier tables to yield modifier tables, keeping their rows, and drops the extraction efficiency tables.
    /// </summary>
    /// <remarks>
    /// <c>TileResource</c> keeps the sustenance resources' values, so every existing row still names the same resource.
    /// </remarks>
    public partial class RS61_GeneraliseYieldModifiers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlayerExtractionEfficiencyModifier",
                schema: "game");

            migrationBuilder.DropTable(
                name: "TechnologyExtractionEfficiencyGrant",
                schema: "technology");

            RenamePlayerModifierTable(migrationBuilder, from: "PlayerSustenanceModifier", to: "PlayerYieldModifier");
            RenameTechnologyGrantTable(migrationBuilder, from: "TechnologySustenanceModifierGrant", to: "TechnologyYieldModifierGrant");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            RenamePlayerModifierTable(migrationBuilder, from: "PlayerYieldModifier", to: "PlayerSustenanceModifier");
            RenameTechnologyGrantTable(migrationBuilder, from: "TechnologyYieldModifierGrant", to: "TechnologySustenanceModifierGrant");

            migrationBuilder.CreateTable(
                name: "PlayerExtractionEfficiencyModifier",
                schema: "game",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AssetId = table.Column<int>(type: "int", nullable: false),
                    FlatValue = table.Column<long>(type: "bigint", nullable: false),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    PercentValue = table.Column<long>(type: "bigint", nullable: false),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    SourceId = table.Column<int>(type: "int", nullable: false),
                    SourceType = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerExtractionEfficiencyModifier", x => x.Id);
                    table.CheckConstraint("CK_PlayerExtractionEfficiencyModifier_HasValue", "[FlatValue] <> 0 OR [PercentValue] <> 0");
                    table.ForeignKey(
                        name: "FK_PlayerExtractionEfficiencyModifier_Asset_AssetId",
                        column: x => x.AssetId,
                        principalSchema: "assets",
                        principalTable: "Asset",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerExtractionEfficiencyModifier_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerExtractionEfficiencyModifier_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TechnologyExtractionEfficiencyGrant",
                schema: "technology",
                columns: table => new
                {
                    TechnologyId = table.Column<int>(type: "int", nullable: false),
                    AssetId = table.Column<int>(type: "int", nullable: false),
                    FlatValue = table.Column<long>(type: "bigint", nullable: false),
                    PercentValue = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyExtractionEfficiencyGrant", x => new { x.TechnologyId, x.AssetId });
                    table.CheckConstraint("CK_TechnologyExtractionEfficiencyGrant_HasValue", "[FlatValue] <> 0 OR [PercentValue] <> 0");
                    table.ForeignKey(
                        name: "FK_TechnologyExtractionEfficiencyGrant_Asset_AssetId",
                        column: x => x.AssetId,
                        principalSchema: "assets",
                        principalTable: "Asset",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TechnologyExtractionEfficiencyGrant_Technology_TechnologyId",
                        column: x => x.TechnologyId,
                        principalSchema: "technology",
                        principalTable: "Technology",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlayerExtractionEfficiencyModifier_AssetId",
                schema: "game",
                table: "PlayerExtractionEfficiencyModifier",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerExtractionEfficiencyModifier_GameId",
                schema: "game",
                table: "PlayerExtractionEfficiencyModifier",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "UX_PlayerExtractionEfficiencyModifier_Player_Source_Asset",
                schema: "game",
                table: "PlayerExtractionEfficiencyModifier",
                columns: new[] { "PlayerId", "SourceType", "SourceId", "AssetId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyExtractionEfficiencyGrant_AssetId",
                schema: "technology",
                table: "TechnologyExtractionEfficiencyGrant",
                column: "AssetId");
        }

        /// <summary>
        /// Renames the per-Player modifier table and every key, constraint and index named after it.
        /// </summary>
        private static void RenamePlayerModifierTable(MigrationBuilder migrationBuilder, string from, string to)
        {
            const string SCHEMA = "game";

            migrationBuilder.DropForeignKey(name: $"FK_{from}_CampaignBiome_BiomeTypeId", schema: SCHEMA, table: from);
            migrationBuilder.DropForeignKey(name: $"FK_{from}_GameIndex_GameId", schema: SCHEMA, table: from);
            migrationBuilder.DropForeignKey(name: $"FK_{from}_Player_PlayerId", schema: SCHEMA, table: from);
            migrationBuilder.DropCheckConstraint(name: $"CK_{from}_HasValue", schema: SCHEMA, table: from);
            migrationBuilder.DropPrimaryKey(name: $"PK_{from}", schema: SCHEMA, table: from);

            migrationBuilder.RenameTable(name: from, schema: SCHEMA, newName: to, newSchema: SCHEMA);

            migrationBuilder.AddPrimaryKey(name: $"PK_{to}", schema: SCHEMA, table: to, column: "Id");
            migrationBuilder.AddCheckConstraint(name: $"CK_{to}_HasValue", schema: SCHEMA, table: to, sql: "[FlatValue] <> 0 OR [PercentValue] <> 0");

            migrationBuilder.RenameIndex(name: $"IX_{from}_BiomeTypeId", schema: SCHEMA, table: to, newName: $"IX_{to}_BiomeTypeId");
            migrationBuilder.RenameIndex(name: $"IX_{from}_GameId", schema: SCHEMA, table: to, newName: $"IX_{to}_GameId");
            migrationBuilder.RenameIndex(name: $"UX_{from}_Player_Source_Resource_Biome", schema: SCHEMA, table: to, newName: $"UX_{to}_Player_Source_Resource_Biome");

            migrationBuilder.AddForeignKey(
                name: $"FK_{to}_CampaignBiome_BiomeTypeId",
                schema: SCHEMA,
                table: to,
                column: "BiomeTypeId",
                principalSchema: "map",
                principalTable: "CampaignBiomes",
                principalColumn: "BiomeTypeId");

            migrationBuilder.AddForeignKey(
                name: $"FK_{to}_GameIndex_GameId",
                schema: SCHEMA,
                table: to,
                column: "GameId",
                principalSchema: "game",
                principalTable: "GameIndex",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: $"FK_{to}_Player_PlayerId",
                schema: SCHEMA,
                table: to,
                column: "PlayerId",
                principalSchema: "game",
                principalTable: "Player",
                principalColumn: "Id");
        }

        /// <summary>
        /// Renames the Technology grant table and every key, constraint and index named after it.
        /// </summary>
        private static void RenameTechnologyGrantTable(MigrationBuilder migrationBuilder, string from, string to)
        {
            const string SCHEMA = "technology";

            migrationBuilder.DropForeignKey(name: $"FK_{from}_CampaignBiome_BiomeTypeId", schema: SCHEMA, table: from);
            migrationBuilder.DropForeignKey(name: $"FK_{from}_Technology_TechnologyId", schema: SCHEMA, table: from);
            migrationBuilder.DropCheckConstraint(name: $"CK_{from}_HasValue", schema: SCHEMA, table: from);
            migrationBuilder.DropPrimaryKey(name: $"PK_{from}", schema: SCHEMA, table: from);

            migrationBuilder.RenameTable(name: from, schema: SCHEMA, newName: to, newSchema: SCHEMA);

            migrationBuilder.AddPrimaryKey(name: $"PK_{to}", schema: SCHEMA, table: to, column: "Id");
            migrationBuilder.AddCheckConstraint(name: $"CK_{to}_HasValue", schema: SCHEMA, table: to, sql: "[FlatValue] <> 0 OR [PercentValue] <> 0");

            migrationBuilder.RenameIndex(name: $"IX_{from}_BiomeTypeId", schema: SCHEMA, table: to, newName: $"IX_{to}_BiomeTypeId");
            migrationBuilder.RenameIndex(name: $"UX_{from}_Technology_Resource_Biome", schema: SCHEMA, table: to, newName: $"UX_{to}_Technology_Resource_Biome");

            migrationBuilder.AddForeignKey(
                name: $"FK_{to}_CampaignBiome_BiomeTypeId",
                schema: SCHEMA,
                table: to,
                column: "BiomeTypeId",
                principalSchema: "map",
                principalTable: "CampaignBiomes",
                principalColumn: "BiomeTypeId");

            migrationBuilder.AddForeignKey(
                name: $"FK_{to}_Technology_TechnologyId",
                schema: SCHEMA,
                table: to,
                column: "TechnologyId",
                principalSchema: "technology",
                principalTable: "Technology",
                principalColumn: "Id");
        }
    }
}
