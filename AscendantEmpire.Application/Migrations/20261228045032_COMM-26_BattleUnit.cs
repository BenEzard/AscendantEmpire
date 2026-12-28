using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class COMM26_BattleUnit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BattleGroupNumber",
                schema: "units",
                table: "UnitInstances");

            migrationBuilder.DropColumn(
                name: "BattleMapTileId",
                schema: "units",
                table: "UnitInstances");

            migrationBuilder.DropColumn(
                name: "BattleMovementRemaining",
                schema: "units",
                table: "UnitInstances");

            migrationBuilder.CreateTable(
                name: "BattleUnit",
                schema: "battle",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BattleId = table.Column<int>(type: "int", nullable: false),
                    UnitInstanceId = table.Column<int>(type: "int", nullable: false),
                    BattleGroupNumber = table.Column<int>(type: "int", nullable: true),
                    BattleMapTileId = table.Column<int>(type: "int", nullable: true),
                    Size = table.Column<int>(type: "int", nullable: false),
                    HealthyCount = table.Column<int>(type: "int", nullable: false),
                    InjuredCount = table.Column<int>(type: "int", nullable: false),
                    BattleMovementRemaining = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BattleUnit", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BattleUnit_Battle_BattleId",
                        column: x => x.BattleId,
                        principalSchema: "battle",
                        principalTable: "Battle",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_BattleUnit_UnitInstances_UnitInstanceId",
                        column: x => x.UnitInstanceId,
                        principalSchema: "units",
                        principalTable: "UnitInstances",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BattleUnit_BattleId",
                schema: "battle",
                table: "BattleUnit",
                column: "BattleId");

            migrationBuilder.CreateIndex(
                name: "IX_BattleUnit_UnitInstanceId",
                schema: "battle",
                table: "BattleUnit",
                column: "UnitInstanceId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BattleUnit",
                schema: "battle");

            migrationBuilder.AddColumn<int>(
                name: "BattleGroupNumber",
                schema: "units",
                table: "UnitInstances",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BattleMapTileId",
                schema: "units",
                table: "UnitInstances",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "BattleMovementRemaining",
                schema: "units",
                table: "UnitInstances",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);
        }
    }
}
