using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class F83_ActedMovementModes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "CampaignMovementAtModeEntry",
                schema: "units",
                table: "UnitInstances",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<int>(
                name: "ActedMovementModes",
                schema: "units",
                table: "Commands",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CampaignMovementAtModeEntry",
                schema: "units",
                table: "UnitInstances");

            migrationBuilder.DropColumn(
                name: "ActedMovementModes",
                schema: "units",
                table: "Commands");
        }
    }
}
