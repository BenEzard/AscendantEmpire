using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class RS150_AddTechnologyMapResourceYieldGrant : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TechnologyMapResourceYieldGrant",
                schema: "technology",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TechnologyId = table.Column<int>(type: "int", nullable: false),
                    MapResourceTypeId = table.Column<int>(type: "int", nullable: false),
                    BiomeTypeId = table.Column<int>(type: "int", nullable: true),
                    CampaignMapGeographyTypeId = table.Column<int>(type: "int", nullable: true),
                    MaximumBonus = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyMapResourceYieldGrant", x => x.Id);
                    table.CheckConstraint("CK_TechnologyMapResourceYieldGrant_MaximumBonus", "[MaximumBonus] > 0");
                    table.ForeignKey(
                        name: "FK_TechnologyMapResourceYieldGrant_CampaignBiome_BiomeTypeId",
                        column: x => x.BiomeTypeId,
                        principalSchema: "map",
                        principalTable: "CampaignBiomes",
                        principalColumn: "BiomeTypeId");
                    table.ForeignKey(
                        name: "FK_TechnologyMapResourceYieldGrant_CampaignGeography_CampaignMapGeographyTypeId",
                        column: x => x.CampaignMapGeographyTypeId,
                        principalSchema: "map",
                        principalTable: "CampaignGeography",
                        principalColumn: "CampaignMapGeographyTypeId");
                    table.ForeignKey(
                        name: "FK_TechnologyMapResourceYieldGrant_MapResourceType_MapResourceTypeId",
                        column: x => x.MapResourceTypeId,
                        principalSchema: "map",
                        principalTable: "MapResourceType",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TechnologyMapResourceYieldGrant_Technology_TechnologyId",
                        column: x => x.TechnologyId,
                        principalSchema: "technology",
                        principalTable: "Technology",
                        principalColumn: "Id");
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_PlayerMapResourceModifier_YieldBonusIsFlat",
                schema: "game",
                table: "PlayerMapResourceModifier",
                sql: "[Target] <> 6 OR [PercentValue] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyMapResourceYieldGrant_BiomeTypeId",
                schema: "technology",
                table: "TechnologyMapResourceYieldGrant",
                column: "BiomeTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyMapResourceYieldGrant_CampaignMapGeographyTypeId",
                schema: "technology",
                table: "TechnologyMapResourceYieldGrant",
                column: "CampaignMapGeographyTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyMapResourceYieldGrant_MapResourceTypeId",
                schema: "technology",
                table: "TechnologyMapResourceYieldGrant",
                column: "MapResourceTypeId");

            migrationBuilder.CreateIndex(
                name: "UX_TechnologyMapResourceYieldGrant_Technology_Type_Biome_Geography",
                schema: "technology",
                table: "TechnologyMapResourceYieldGrant",
                columns: new[] { "TechnologyId", "MapResourceTypeId", "BiomeTypeId", "CampaignMapGeographyTypeId" },
                unique: true);

            // EXEC gives CREATE PROCEDURE its own batch, which a generated migration script needs.
            migrationBuilder.Sql("""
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
            // The procedure without the table this drops.
            migrationBuilder.Sql("""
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
                    DELETE FROM technology.TechnologyOfficerRankGrant WHERE TechnologyId = @Id;
                    DELETE FROM technology.TechnologyPrerequisite WHERE TechnologyId = @Id OR PrerequisiteTechnologyId = @Id;
                    DELETE FROM technology.TechnologyRequirement WHERE TechnologyId = @Id;
                    DELETE FROM technology.TechnologyAcquisitionCost WHERE TechnologyId = @Id;

                    DELETE FROM technology.Technology WHERE Id = @Id;

                    COMMIT;
                END;');
                """);

            migrationBuilder.DropTable(
                name: "TechnologyMapResourceYieldGrant",
                schema: "technology");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PlayerMapResourceModifier_YieldBonusIsFlat",
                schema: "game",
                table: "PlayerMapResourceModifier");
        }
    }
}
