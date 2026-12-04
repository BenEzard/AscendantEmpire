using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class GS15_AddGameConfigurationSetupOptions : Migration
    {
        /// <inheritdoc />
        /// <remarks>
        /// No <c>defaultValue</c>, and nothing backfilled: existing games are being deleted rather than carried forward, so this needs
        /// <c>game.GameConfiguration</c> to be empty when it runs. An empty string would satisfy SQL Server and then survive as a DEFAULT constraint
        /// holding a value that is not valid JSON.
        /// </remarks>
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SetupOptions",
                schema: "game",
                table: "GameConfiguration",
                type: "nvarchar(max)",
                nullable: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SetupOptions",
                schema: "game",
                table: "GameConfiguration");
        }
    }
}
