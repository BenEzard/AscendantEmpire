using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class UD84_WeaponTrajectory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Trajectory",
                schema: "unitdesigns",
                table: "UnitComponentWeapon",
                type: "int",
                nullable: true);

            // A ranged weapon must have a trajectory: 0 is Arcing, 1 is DirectFire. EXEC lets a generated script compile before the column exists.
            migrationBuilder.Sql("""
                EXEC(N'UPDATE weapon
                SET Trajectory = CASE WHEN component.Code = N''sling'' THEN 0 ELSE 1 END
                FROM unitdesigns.UnitComponentWeapon AS weapon
                INNER JOIN unitdesigns.UnitComponent AS component ON component.Id = weapon.UnitComponentId
                WHERE weapon.MaximumRange > 1;');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Trajectory",
                schema: "unitdesigns",
                table: "UnitComponentWeapon");
        }
    }
}
