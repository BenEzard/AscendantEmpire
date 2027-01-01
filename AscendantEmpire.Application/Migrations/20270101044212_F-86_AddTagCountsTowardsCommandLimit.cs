using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class F86_AddTagCountsTowardsCommandLimit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Hand-edited from false, which would exempt every existing organisation.
            migrationBuilder.AddColumn<bool>(
                name: "CountsTowardsCommandLimit",
                schema: "unitdesigns",
                table: "Tag",
                type: "bit",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CountsTowardsCommandLimit",
                schema: "unitdesigns",
                table: "Tag");
        }
    }
}
