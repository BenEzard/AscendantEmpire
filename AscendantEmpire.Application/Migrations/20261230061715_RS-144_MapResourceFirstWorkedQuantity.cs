using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class RS144_MapResourceFirstWorkedQuantity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "FirstWorkedQuantity",
                schema: "game",
                table: "MapResourceInstance",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_MapResourceInstance_FirstWorkedQuantityPositive",
                schema: "game",
                table: "MapResourceInstance",
                sql: "[FirstWorkedQuantity] IS NULL OR [FirstWorkedQuantity] > 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_MapResourceInstance_FirstWorkedQuantityPositive",
                schema: "game",
                table: "MapResourceInstance");

            migrationBuilder.DropColumn(
                name: "FirstWorkedQuantity",
                schema: "game",
                table: "MapResourceInstance");
        }
    }
}
