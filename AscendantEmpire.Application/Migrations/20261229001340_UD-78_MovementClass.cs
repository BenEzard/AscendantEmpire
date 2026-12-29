using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class UD78_MovementClass : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MovementClass",
                schema: "unitdesigns",
                table: "UnitComponentBody",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MovementClass",
                schema: "unitdesigns",
                table: "CompiledUnitTemplate",
                type: "int",
                nullable: true);

            // Every existing Land row (MovementDomain 0) becomes Foot (0). Matched on the domain rather than the primary key, so one call covers them all.
            migrationBuilder.UpdateData(
                schema: "unitdesigns",
                table: "UnitComponentBody",
                keyColumn: "MovementDomain",
                keyValue: 0,
                column: "MovementClass",
                value: 0);

            migrationBuilder.UpdateData(
                schema: "unitdesigns",
                table: "CompiledUnitTemplate",
                keyColumn: "MovementDomain",
                keyValue: 0,
                column: "MovementClass",
                value: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MovementClass",
                schema: "unitdesigns",
                table: "UnitComponentBody");

            migrationBuilder.DropColumn(
                name: "MovementClass",
                schema: "unitdesigns",
                table: "CompiledUnitTemplate");
        }
    }
}
