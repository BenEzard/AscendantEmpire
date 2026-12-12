using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class T23_AddTechnologyRequirement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TechnologyRequirement",
                schema: "technology",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TechnologyId = table.Column<int>(type: "int", nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    RequiredCount = table.Column<int>(type: "int", nullable: false),
                    BiomeTypeId = table.Column<int>(type: "int", nullable: true),
                    CampaignMapGeographyTypeId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyRequirement", x => x.Id);
                    table.CheckConstraint("CK_TechnologyRequirement_RequiredCount", "[RequiredCount] >= 1");
                    table.ForeignKey(
                        name: "FK_TechnologyRequirement_CampaignBiome_BiomeTypeId",
                        column: x => x.BiomeTypeId,
                        principalSchema: "map",
                        principalTable: "CampaignBiomes",
                        principalColumn: "BiomeTypeId");
                    table.ForeignKey(
                        name: "FK_TechnologyRequirement_CampaignGeography_CampaignMapGeographyTypeId",
                        column: x => x.CampaignMapGeographyTypeId,
                        principalSchema: "map",
                        principalTable: "CampaignGeography",
                        principalColumn: "CampaignMapGeographyTypeId");
                    table.ForeignKey(
                        name: "FK_TechnologyRequirement_Technology_TechnologyId",
                        column: x => x.TechnologyId,
                        principalSchema: "technology",
                        principalTable: "Technology",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyRequirement_BiomeTypeId",
                schema: "technology",
                table: "TechnologyRequirement",
                column: "BiomeTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyRequirement_CampaignMapGeographyTypeId",
                schema: "technology",
                table: "TechnologyRequirement",
                column: "CampaignMapGeographyTypeId");

            migrationBuilder.CreateIndex(
                name: "UX_TechnologyRequirement_Technology_Kind_Biome_Geography",
                schema: "technology",
                table: "TechnologyRequirement",
                columns: new[] { "TechnologyId", "Kind", "BiomeTypeId", "CampaignMapGeographyTypeId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TechnologyRequirement",
                schema: "technology");
        }
    }
}
