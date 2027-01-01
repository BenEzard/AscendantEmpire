using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class CM102_AddMapResourceDiscoveryGrants : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_PlayerMapResourceModifier_Player_Source_Type_Target_Biome_Geography",
                schema: "game",
                table: "PlayerMapResourceModifier");

            migrationBuilder.AlterColumn<int>(
                name: "MapResourceTypeId",
                schema: "game",
                table: "PlayerMapResourceModifier",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<int>(
                name: "MapResourceCategoryId",
                schema: "game",
                table: "PlayerMapResourceModifier",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TechnologyMapResourceDiscoveryGrant",
                schema: "technology",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TechnologyId = table.Column<int>(type: "int", nullable: false),
                    MapResourceTypeId = table.Column<int>(type: "int", nullable: true),
                    MapResourceCategoryId = table.Column<int>(type: "int", nullable: true),
                    FlatValue = table.Column<long>(type: "bigint", nullable: false),
                    PercentValue = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyMapResourceDiscoveryGrant", x => x.Id);
                    table.CheckConstraint("CK_TechnologyMapResourceDiscoveryGrant_HasValue", "[FlatValue] <> 0 OR [PercentValue] <> 0");
                    table.CheckConstraint("CK_TechnologyMapResourceDiscoveryGrant_OneTarget", "([MapResourceTypeId] IS NULL AND [MapResourceCategoryId] IS NOT NULL) OR ([MapResourceTypeId] IS NOT NULL AND [MapResourceCategoryId] IS NULL)");
                    table.ForeignKey(
                        name: "FK_TechnologyMapResourceDiscoveryGrant_MapResourceCategory_MapResourceCategoryId",
                        column: x => x.MapResourceCategoryId,
                        principalSchema: "map",
                        principalTable: "MapResourceCategory",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TechnologyMapResourceDiscoveryGrant_MapResourceType_MapResourceTypeId",
                        column: x => x.MapResourceTypeId,
                        principalSchema: "map",
                        principalTable: "MapResourceType",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TechnologyMapResourceDiscoveryGrant_Technology_TechnologyId",
                        column: x => x.TechnologyId,
                        principalSchema: "technology",
                        principalTable: "Technology",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TechnologyMapResourceUnlockGrant",
                schema: "technology",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TechnologyId = table.Column<int>(type: "int", nullable: false),
                    MapResourceTypeId = table.Column<int>(type: "int", nullable: false),
                    LayerNumber = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyMapResourceUnlockGrant", x => x.Id);
                    table.CheckConstraint("CK_TechnologyMapResourceUnlockGrant_LayerNumber", "[LayerNumber] >= 2");
                    table.ForeignKey(
                        name: "FK_TechnologyMapResourceUnlockGrant_MapResourceType_MapResourceTypeId",
                        column: x => x.MapResourceTypeId,
                        principalSchema: "map",
                        principalTable: "MapResourceType",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TechnologyMapResourceUnlockGrant_Technology_TechnologyId",
                        column: x => x.TechnologyId,
                        principalSchema: "technology",
                        principalTable: "Technology",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlayerMapResourceModifier_MapResourceCategoryId",
                schema: "game",
                table: "PlayerMapResourceModifier",
                column: "MapResourceCategoryId");

            migrationBuilder.CreateIndex(
                name: "UX_PlayerMapResourceModifier_Player_Source_Type_Category_Target_Biome_Geography",
                schema: "game",
                table: "PlayerMapResourceModifier",
                columns: new[] { "PlayerId", "SourceType", "SourceId", "MapResourceTypeId", "MapResourceCategoryId", "Target", "BiomeTypeId", "CampaignMapGeographyTypeId" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_PlayerMapResourceModifier_OneTarget",
                schema: "game",
                table: "PlayerMapResourceModifier",
                sql: "([MapResourceTypeId] IS NULL AND [MapResourceCategoryId] IS NOT NULL) OR ([MapResourceTypeId] IS NOT NULL AND [MapResourceCategoryId] IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyMapResourceDiscoveryGrant_MapResourceCategoryId",
                schema: "technology",
                table: "TechnologyMapResourceDiscoveryGrant",
                column: "MapResourceCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyMapResourceDiscoveryGrant_MapResourceTypeId",
                schema: "technology",
                table: "TechnologyMapResourceDiscoveryGrant",
                column: "MapResourceTypeId");

            migrationBuilder.CreateIndex(
                name: "UX_TechnologyMapResourceDiscoveryGrant_Technology_Type_Category",
                schema: "technology",
                table: "TechnologyMapResourceDiscoveryGrant",
                columns: new[] { "TechnologyId", "MapResourceTypeId", "MapResourceCategoryId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyMapResourceUnlockGrant_MapResourceTypeId",
                schema: "technology",
                table: "TechnologyMapResourceUnlockGrant",
                column: "MapResourceTypeId");

            migrationBuilder.CreateIndex(
                name: "UX_TechnologyMapResourceUnlockGrant_Technology_Type_Layer",
                schema: "technology",
                table: "TechnologyMapResourceUnlockGrant",
                columns: new[] { "TechnologyId", "MapResourceTypeId", "LayerNumber" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_PlayerMapResourceModifier_MapResourceCategory_MapResourceCategoryId",
                schema: "game",
                table: "PlayerMapResourceModifier",
                column: "MapResourceCategoryId",
                principalSchema: "map",
                principalTable: "MapResourceCategory",
                principalColumn: "Id");

            ReplaceDeleteTechnologyProcedure(
                migrationBuilder,
                """
                DELETE FROM technology.TechnologyMapResourceUnlockGrant WHERE TechnologyId = @Id;
                DELETE FROM technology.TechnologyMapResourceDiscoveryGrant WHERE TechnologyId = @Id;
                """);
        }

        /// <summary>
        /// Replaces technology.DeleteTechnology, which removes a technology and everything that references it.
        /// </summary>
        /// <remarks>
        /// Hand-written: EF cannot regenerate it from the model, so it must be carried over if the migrations are ever flattened again.
        /// </remarks>
        /// <param name="addedDeletes">The deletes this migration's tables need, or empty to restore the version before it.</param>
        private static void ReplaceDeleteTechnologyProcedure(MigrationBuilder migrationBuilder, string addedDeletes)
        {
            // EXEC gives CREATE PROCEDURE its own batch, which a generated migration script needs.
            migrationBuilder.Sql($"""
                EXEC(N'CREATE OR ALTER PROCEDURE technology.DeleteTechnology
                    @Code nvarchar(100)
                AS
                BEGIN
                    SET NOCOUNT ON;
                    SET XACT_ABORT ON;

                    DECLARE @Id int = (SELECT Id FROM technology.Technology WHERE Code = @Code);

                    IF @Id IS NULL
                    BEGIN
                        THROW 50000, ''No technology has that code.'', 1;
                    END;

                    BEGIN TRANSACTION;

                    UPDATE technology.PlayerResearchState SET CurrentTechnologyId = NULL WHERE CurrentTechnologyId = @Id;
                    UPDATE technology.PlayerResearchState SET NextTechnologyId = NULL WHERE NextTechnologyId = @Id;
                    DELETE FROM technology.PlayerTechnology WHERE TechnologyId = @Id;

                    DELETE FROM technology.TechnologyExperienceType WHERE TechnologyId = @Id;
                    DELETE FROM technology.TechnologyGrant WHERE TechnologyId = @Id;
                    DELETE FROM technology.TechnologyYieldModifierGrant WHERE TechnologyId = @Id;
                    DELETE FROM technology.TechnologyMapResourceYieldGrant WHERE TechnologyId = @Id;
                    {addedDeletes}
                    DELETE FROM technology.TechnologyOfficerRankGrant WHERE TechnologyId = @Id;
                    DELETE FROM technology.TechnologyPrerequisite WHERE TechnologyId = @Id OR PrerequisiteTechnologyId = @Id;
                    DELETE FROM technology.TechnologyRequirement WHERE TechnologyId = @Id;
                    DELETE FROM technology.TechnologyAcquisitionCost WHERE TechnologyId = @Id;

                    DELETE FROM technology.Technology WHERE Id = @Id;

                    COMMIT;
                END;');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            ReplaceDeleteTechnologyProcedure(migrationBuilder, addedDeletes: string.Empty);

            // A modifier to a category has no type to fall back to once the column is required again.
            migrationBuilder.Sql("DELETE FROM game.PlayerMapResourceModifier WHERE MapResourceTypeId IS NULL;");

            migrationBuilder.DropForeignKey(
                name: "FK_PlayerMapResourceModifier_MapResourceCategory_MapResourceCategoryId",
                schema: "game",
                table: "PlayerMapResourceModifier");

            migrationBuilder.DropTable(
                name: "TechnologyMapResourceDiscoveryGrant",
                schema: "technology");

            migrationBuilder.DropTable(
                name: "TechnologyMapResourceUnlockGrant",
                schema: "technology");

            migrationBuilder.DropIndex(
                name: "IX_PlayerMapResourceModifier_MapResourceCategoryId",
                schema: "game",
                table: "PlayerMapResourceModifier");

            migrationBuilder.DropIndex(
                name: "UX_PlayerMapResourceModifier_Player_Source_Type_Category_Target_Biome_Geography",
                schema: "game",
                table: "PlayerMapResourceModifier");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PlayerMapResourceModifier_OneTarget",
                schema: "game",
                table: "PlayerMapResourceModifier");

            migrationBuilder.DropColumn(
                name: "MapResourceCategoryId",
                schema: "game",
                table: "PlayerMapResourceModifier");

            migrationBuilder.AlterColumn<int>(
                name: "MapResourceTypeId",
                schema: "game",
                table: "PlayerMapResourceModifier",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "UX_PlayerMapResourceModifier_Player_Source_Type_Target_Biome_Geography",
                schema: "game",
                table: "PlayerMapResourceModifier",
                columns: new[] { "PlayerId", "SourceType", "SourceId", "MapResourceTypeId", "Target", "BiomeTypeId", "CampaignMapGeographyTypeId" },
                unique: true);
        }
    }
}
