using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class GS14_CampaignMapPreview : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BiomeMapPath",
                schema: "mapgallery",
                table: "CampaignMapGalleryIndex");

            migrationBuilder.DropColumn(
                name: "GeographyMapPath",
                schema: "mapgallery",
                table: "CampaignMapGalleryIndex");

            migrationBuilder.AddColumn<int>(
                name: "PreviewVersion",
                schema: "mapgallery",
                table: "CampaignMapGalleryIndex",
                type: "int",
                nullable: false,
                defaultValue: 1)
                .Annotation("Relational:DefaultConstraintName", "DF_CampaignMapGalleryIndex_PreviewVersion");

            migrationBuilder.CreateTable(
                name: "CampaignMapPreview",
                schema: "mapgallery",
                columns: table => new
                {
                    CampaignMapGalleryIndexId = table.Column<int>(type: "int", nullable: false),
                    GeographyPng = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    BiomePng = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    RenderedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SourcePreviewVersion = table.Column<int>(type: "int", nullable: false),
                    RendererVersion = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignMapPreview", x => x.CampaignMapGalleryIndexId);
                    table.ForeignKey(
                        name: "FK_CampaignMapPreview_CampaignMapGalleryIndex_CampaignMapGalleryIndexId",
                        column: x => x.CampaignMapGalleryIndexId,
                        principalSchema: "mapgallery",
                        principalTable: "CampaignMapGalleryIndex",
                        principalColumn: "Id");
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CampaignMapPreview",
                schema: "mapgallery");

            migrationBuilder.DropColumn(
                name: "PreviewVersion",
                schema: "mapgallery",
                table: "CampaignMapGalleryIndex")
                .Annotation("Relational:DefaultConstraintName", "DF_CampaignMapGalleryIndex_PreviewVersion");

            migrationBuilder.AddColumn<string>(
                name: "BiomeMapPath",
                schema: "mapgallery",
                table: "CampaignMapGalleryIndex",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GeographyMapPath",
                schema: "mapgallery",
                table: "CampaignMapGalleryIndex",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);
        }
    }
}
