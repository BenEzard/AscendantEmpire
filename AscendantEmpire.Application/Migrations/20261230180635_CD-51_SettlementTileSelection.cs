using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class CD51_SettlementTileSelection : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_SettlementExpansionTile_Settlement_Order",
                schema: "settlement",
                table: "SettlementExpansionTiles");

            migrationBuilder.AddColumn<long>(
                name: "SpareWorkers",
                schema: "settlement",
                table: "Settlements",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AlterColumn<int>(
                name: "ExpansionOrder",
                schema: "settlement",
                table: "SettlementExpansionTiles",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<int>(
                name: "Selection",
                schema: "settlement",
                table: "SettlementExpansionTiles",
                type: "int",
                nullable: false,
                defaultValue: 1); // Player

            migrationBuilder.CreateIndex(
                name: "UX_SettlementExpansionTile_Settlement_Order",
                schema: "settlement",
                table: "SettlementExpansionTiles",
                columns: new[] { "SettlementId", "ExpansionOrder" },
                unique: true,
                filter: "[ExpansionOrder] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_SettlementExpansionTile_Settlement_Order",
                schema: "settlement",
                table: "SettlementExpansionTiles");

            migrationBuilder.DropColumn(
                name: "SpareWorkers",
                schema: "settlement",
                table: "Settlements");

            migrationBuilder.DropColumn(
                name: "Selection",
                schema: "settlement",
                table: "SettlementExpansionTiles");

            migrationBuilder.AlterColumn<int>(
                name: "ExpansionOrder",
                schema: "settlement",
                table: "SettlementExpansionTiles",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "UX_SettlementExpansionTile_Settlement_Order",
                schema: "settlement",
                table: "SettlementExpansionTiles",
                columns: new[] { "SettlementId", "ExpansionOrder" },
                unique: true);
        }
    }
}
