using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class F43_AddOfficerRankUnlocks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsUnlocked",
                schema: "military",
                table: "PlayerOfficerRank",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "TechnologyOfficerRankGrant",
                schema: "technology",
                columns: table => new
                {
                    TechnologyId = table.Column<int>(type: "int", nullable: false),
                    MovementDomain = table.Column<int>(type: "int", nullable: false),
                    Level = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyOfficerRankGrant", x => new { x.TechnologyId, x.MovementDomain, x.Level });
                    table.ForeignKey(
                        name: "FK_TechnologyOfficerRankGrant_Technology_TechnologyId",
                        column: x => x.TechnologyId,
                        principalSchema: "technology",
                        principalTable: "Technology",
                        principalColumn: "Id");
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TechnologyOfficerRankGrant",
                schema: "technology");

            migrationBuilder.DropColumn(
                name: "IsUnlocked",
                schema: "military",
                table: "PlayerOfficerRank");
        }
    }
}
