using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class RS41_AddCarryingWeightAndCapacity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "CarryingCapacity",
                schema: "unitdesigns",
                table: "UnitComponent",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "CarryingCapacity",
                schema: "unitdesigns",
                table: "CompiledUnitTemplate",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "CarryingWeight",
                schema: "assets",
                table: "Asset",
                type: "bigint",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CarryingCapacity",
                schema: "unitdesigns",
                table: "UnitComponent");

            migrationBuilder.DropColumn(
                name: "CarryingCapacity",
                schema: "unitdesigns",
                table: "CompiledUnitTemplate");

            migrationBuilder.DropColumn(
                name: "CarryingWeight",
                schema: "assets",
                table: "Asset");
        }
    }
}
