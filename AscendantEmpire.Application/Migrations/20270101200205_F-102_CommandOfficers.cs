using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class F102_CommandOfficers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CommandOfficers",
                schema: "units",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CommandId = table.Column<int>(type: "int", nullable: false),
                    SuperiorOfficerId = table.Column<int>(type: "int", nullable: true),
                    MovementDomain = table.Column<int>(type: "int", nullable: false),
                    Level = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommandOfficers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CommandOfficers_CommandOfficers_SuperiorOfficerId",
                        column: x => x.SuperiorOfficerId,
                        principalSchema: "units",
                        principalTable: "CommandOfficers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_CommandOfficers_Commands_CommandId",
                        column: x => x.CommandId,
                        principalSchema: "units",
                        principalTable: "Commands",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CommandOfficerUnits",
                schema: "units",
                columns: table => new
                {
                    CommandOfficerId = table.Column<int>(type: "int", nullable: false),
                    UnitInstanceId = table.Column<int>(type: "int", nullable: false),
                    Troops = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommandOfficerUnits", x => new { x.CommandOfficerId, x.UnitInstanceId });
                    table.ForeignKey(
                        name: "FK_CommandOfficerUnits_CommandOfficers_CommandOfficerId",
                        column: x => x.CommandOfficerId,
                        principalSchema: "units",
                        principalTable: "CommandOfficers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CommandOfficerUnits_UnitInstances_UnitInstanceId",
                        column: x => x.UnitInstanceId,
                        principalSchema: "units",
                        principalTable: "UnitInstances",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CommandOfficers_CommandId",
                schema: "units",
                table: "CommandOfficers",
                column: "CommandId");

            migrationBuilder.CreateIndex(
                name: "IX_CommandOfficers_SuperiorOfficerId",
                schema: "units",
                table: "CommandOfficers",
                column: "SuperiorOfficerId");

            migrationBuilder.CreateIndex(
                name: "IX_CommandOfficerUnits_UnitInstanceId",
                schema: "units",
                table: "CommandOfficerUnits",
                column: "UnitInstanceId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CommandOfficerUnits",
                schema: "units");

            migrationBuilder.DropTable(
                name: "CommandOfficers",
                schema: "units");
        }
    }
}
