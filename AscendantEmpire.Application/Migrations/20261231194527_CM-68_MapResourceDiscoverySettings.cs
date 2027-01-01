using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class CM68_MapResourceDiscoverySettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "IsDiscoverableByDefault",
                schema: "map",
                table: "MapResourceType",
                newName: "IsLockedUntilTechnology");

            // The two columns have opposite meanings, so a rename alone would lock every type that was open.
            migrationBuilder.Sql("EXEC(N'UPDATE map.MapResourceType SET IsLockedUntilTechnology = CASE WHEN IsLockedUntilTechnology = 1 THEN 0 ELSE 1 END;');");

            migrationBuilder.AddColumn<bool>(
                name: "IsLockedUntilTechnology",
                schema: "map",
                table: "MapResourceTypeLayer",
                type: "bit",
                nullable: false,
                defaultValue: false);

            // Deeper layers were always closed by default, and the first layer never has a lock of its own.
            migrationBuilder.Sql("EXEC(N'UPDATE map.MapResourceTypeLayer SET IsLockedUntilTechnology = 1 WHERE LayerNumber > 1;');");

            migrationBuilder.AddColumn<bool>(
                name: "IsFoundOnSight",
                schema: "map",
                table: "MapResourceType",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsLockedUntilTechnology",
                schema: "map",
                table: "MapResourceTypeLayer");

            migrationBuilder.DropColumn(
                name: "IsFoundOnSight",
                schema: "map",
                table: "MapResourceType");

            migrationBuilder.RenameColumn(
                name: "IsLockedUntilTechnology",
                schema: "map",
                table: "MapResourceType",
                newName: "IsDiscoverableByDefault");

            // The two columns have opposite meanings, so a rename alone would open every type that was locked.
            migrationBuilder.Sql("EXEC(N'UPDATE map.MapResourceType SET IsDiscoverableByDefault = CASE WHEN IsDiscoverableByDefault = 1 THEN 0 ELSE 1 END;');");
        }
    }
}
