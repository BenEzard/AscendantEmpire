using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class CD14_AddForceBuildingStructure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BuildingStructureInstanceId",
                schema: "units",
                table: "UnitInstances",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_UnitInstances_BuildingStructureInstanceId",
                schema: "units",
                table: "UnitInstances",
                column: "BuildingStructureInstanceId",
                unique: true,
                filter: "[BuildingStructureInstanceId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_UnitInstances_StructureInstances_BuildingStructureInstanceId",
                schema: "units",
                table: "UnitInstances",
                column: "BuildingStructureInstanceId",
                principalSchema: "game",
                principalTable: "StructureInstances",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_UnitInstances_StructureInstances_BuildingStructureInstanceId",
                schema: "units",
                table: "UnitInstances");

            migrationBuilder.DropIndex(
                name: "IX_UnitInstances_BuildingStructureInstanceId",
                schema: "units",
                table: "UnitInstances");

            migrationBuilder.DropColumn(
                name: "BuildingStructureInstanceId",
                schema: "units",
                table: "UnitInstances");
        }
    }
}
