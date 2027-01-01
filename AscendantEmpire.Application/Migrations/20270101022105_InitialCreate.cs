using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "assets");

            migrationBuilder.EnsureSchema(
                name: "system");

            migrationBuilder.EnsureSchema(
                name: "battle");

            migrationBuilder.EnsureSchema(
                name: "map");

            migrationBuilder.EnsureSchema(
                name: "settlement");

            migrationBuilder.EnsureSchema(
                name: "game");

            migrationBuilder.EnsureSchema(
                name: "mapgallery");

            migrationBuilder.EnsureSchema(
                name: "units");

            migrationBuilder.EnsureSchema(
                name: "unitdesigns");

            migrationBuilder.EnsureSchema(
                name: "technology");

            migrationBuilder.EnsureSchema(
                name: "util");

            migrationBuilder.EnsureSchema(
                name: "military");

            migrationBuilder.EnsureSchema(
                name: "turns");

            migrationBuilder.EnsureSchema(
                name: "auth");

            migrationBuilder.EnsureSchema(
                name: "structure");

            migrationBuilder.CreateTable(
                name: "AssetMetaCategory",
                schema: "assets",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IconPath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssetMetaCategory", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BackgroundProcessing",
                schema: "system",
                columns: table => new
                {
                    ProcessingId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProcessType = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    StartedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ErrorMessage = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ResultReference = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ProgressPercent = table.Column<byte>(type: "tinyint", nullable: false),
                    MetadataJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Warnings = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BackgroundProcessing", x => x.ProcessingId);
                });

            migrationBuilder.CreateTable(
                name: "BattleMapBiomes",
                schema: "map",
                columns: table => new
                {
                    BattleMapBiomeTypeId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    MapEditorHtmlColor = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    MapEditorIcon = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BattleMapBiomes", x => x.BattleMapBiomeTypeId);
                });

            migrationBuilder.CreateTable(
                name: "Building",
                schema: "settlement",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ImagePath = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    MinSettlementTier = table.Column<int>(type: "int", nullable: false),
                    MaxSettlementTier = table.Column<int>(type: "int", nullable: true),
                    UpgradesFromBuildingId = table.Column<int>(type: "int", nullable: true),
                    Footprint = table.Column<int>(type: "int", nullable: false),
                    CoExistInSettlement = table.Column<int>(type: "int", nullable: true),
                    CoExistInEmpire = table.Column<int>(type: "int", nullable: true),
                    BuildPointsRequired = table.Column<long>(type: "bigint", nullable: false),
                    MaxHitPoints = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Building", x => x.Id);
                    table.CheckConstraint("CK_Building_BuildPointsRequired", "[BuildPointsRequired] >= 0");
                    table.CheckConstraint("CK_Building_CoExist", "([CoExistInSettlement] IS NULL OR [CoExistInSettlement] >= 1) AND ([CoExistInEmpire] IS NULL OR [CoExistInEmpire] >= 1)");
                    table.CheckConstraint("CK_Building_Footprint", "[Footprint] >= 0");
                    table.CheckConstraint("CK_Building_MaxHitPoints", "[MaxHitPoints] > 0");
                    table.CheckConstraint("CK_Building_TierRange", "[MaxSettlementTier] IS NULL OR [MaxSettlementTier] >= [MinSettlementTier]");
                    table.ForeignKey(
                        name: "FK_Building_Building_UpgradesFromBuildingId",
                        column: x => x.UpgradesFromBuildingId,
                        principalSchema: "settlement",
                        principalTable: "Building",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "CampaignBiomes",
                schema: "map",
                columns: table => new
                {
                    BiomeTypeId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    MovementCost = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    DoesBlockSight = table.Column<bool>(type: "bit", nullable: false),
                    IsWater = table.Column<bool>(type: "bit", nullable: false),
                    IsTraversable = table.Column<bool>(type: "bit", nullable: false),
                    RegenerationPercent = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: true),
                    LabourRequirement = table.Column<int>(type: "int", nullable: false),
                    IsPaintableOnCampaignMap = table.Column<bool>(type: "bit", nullable: false),
                    MapEditorHtmlColor = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CanBeElevated = table.Column<bool>(type: "bit", nullable: false),
                    BaseForageValue = table.Column<long>(type: "bigint", nullable: true),
                    BaseHuntValue = table.Column<long>(type: "bigint", nullable: true),
                    BaseFishValue = table.Column<long>(type: "bigint", nullable: true),
                    BaseRiverFishValue = table.Column<long>(type: "bigint", nullable: true),
                    BaseFodderValue = table.Column<long>(type: "bigint", nullable: true),
                    BaseBoneValue = table.Column<long>(type: "bigint", nullable: true),
                    BaseWoodValue = table.Column<long>(type: "bigint", nullable: true),
                    BaseStoneValue = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignBiomes", x => x.BiomeTypeId);
                });

            migrationBuilder.CreateTable(
                name: "CampaignGeography",
                schema: "map",
                columns: table => new
                {
                    CampaignMapGeographyTypeId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    RelativeElevation = table.Column<int>(type: "int", nullable: false),
                    MovementCost = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    IsWater = table.Column<bool>(type: "bit", nullable: false),
                    IsTraversable = table.Column<bool>(type: "bit", nullable: false),
                    MapEditorIcon = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    IsPaintableOnCampaignMap = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignGeography", x => x.CampaignMapGeographyTypeId);
                });

            migrationBuilder.CreateTable(
                name: "CampaignMapGalleryIndex",
                schema: "mapgallery",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MapName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Width = table.Column<int>(type: "int", nullable: false),
                    Height = table.Column<int>(type: "int", nullable: false),
                    CreationStatus = table.Column<int>(type: "int", nullable: false),
                    ProgressPercent = table.Column<byte>(type: "tinyint", nullable: false),
                    CreationEngine = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ErrorMessage = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PropertiesJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CampaignMapOffsetId = table.Column<int>(type: "int", nullable: false),
                    HorizontalWrap = table.Column<bool>(type: "bit", nullable: false),
                    VerticalWrap = table.Column<bool>(type: "bit", nullable: false),
                    GeographyMapPath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    BiomeMapPath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignMapGalleryIndex", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ExperienceType",
                schema: "technology",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IconPath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExperienceType", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "GameIndex",
                schema: "game",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CampaignMapIndexId = table.Column<int>(type: "int", nullable: false),
                    GameName = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    NumberOfPlayers = table.Column<int>(type: "int", nullable: false),
                    CreationStatus = table.Column<int>(type: "int", nullable: false),
                    PlayStatus = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    GenerationSeed = table.Column<long>(type: "bigint", nullable: false),
                    CampaignMapSeed = table.Column<long>(type: "bigint", nullable: false),
                    BattleMapSize = table.Column<int>(type: "int", nullable: false),
                    CampaignMapOffsetId = table.Column<int>(type: "int", nullable: false),
                    MapWidth = table.Column<int>(type: "int", nullable: false),
                    MapHeight = table.Column<int>(type: "int", nullable: false),
                    HorizontalWrap = table.Column<bool>(type: "bit", nullable: false),
                    VerticalWrap = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GameIndex", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MapResourceCategory",
                schema: "map",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MapResourceCategory", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Numbers",
                schema: "util",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Numbers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "StorageClass",
                schema: "assets",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StorageClass", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Structures",
                schema: "structure",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RecordTypeId = table.Column<int>(type: "int", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    RequiresSlotType = table.Column<int>(type: "int", nullable: false),
                    AllowedPositions = table.Column<int>(type: "int", nullable: false),
                    CanBeBuiltOnCampaignMap = table.Column<bool>(type: "bit", nullable: false),
                    CanBeBuiltOnBattleMap = table.Column<bool>(type: "bit", nullable: false),
                    DualMapBuildTrigger = table.Column<bool>(type: "bit", nullable: false),
                    BuildPointsRequired = table.Column<long>(type: "bigint", nullable: false),
                    SightRange = table.Column<int>(type: "int", nullable: false),
                    SightDirection = table.Column<int>(type: "int", nullable: false),
                    Asserts = table.Column<int>(type: "int", nullable: false),
                    MapImagePath = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    FullImagePath = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Structures", x => x.Id);
                    table.CheckConstraint("CK_Structures_Asserts", "[Asserts] IN (1, 2)");
                });

            migrationBuilder.CreateTable(
                name: "SupplySet",
                schema: "assets",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SupplyType = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplySet", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TagType",
                schema: "unitdesigns",
                columns: table => new
                {
                    TagTypeId = table.Column<int>(type: "int", nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsInheritedToBase = table.Column<bool>(type: "bit", nullable: false),
                    Colour = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Icon = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TagType", x => x.TagTypeId);
                });

            migrationBuilder.CreateTable(
                name: "Technology",
                schema: "technology",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IconPath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Era = table.Column<int>(type: "int", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    TreeColumn = table.Column<int>(type: "int", nullable: true),
                    TreeRow = table.Column<int>(type: "int", nullable: true),
                    DirectedRequired = table.Column<int>(type: "int", nullable: true),
                    ExperienceRequired = table.Column<int>(type: "int", nullable: true),
                    DiffusionRequired = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Technology", x => x.Id);
                    table.CheckConstraint("CK_Technology_AtLeastOneBucket", "[DirectedRequired] IS NOT NULL OR [ExperienceRequired] IS NOT NULL OR [DiffusionRequired] IS NOT NULL");
                });

            migrationBuilder.CreateTable(
                name: "UnitComponent",
                schema: "unitdesigns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DesignerImagePath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ComponentType = table.Column<int>(type: "int", nullable: false),
                    Weight = table.Column<long>(type: "bigint", nullable: false),
                    Sight = table.Column<long>(type: "bigint", nullable: true),
                    Detection = table.Column<long>(type: "bigint", nullable: true),
                    Visibility = table.Column<long>(type: "bigint", nullable: true),
                    CarryingCapacity = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnitComponent", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Users",
                schema: "auth",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Username = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    PasswordHash = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    InactiveAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    InactiveReasonType = table.Column<int>(type: "int", nullable: false, defaultValue: 1)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AssetCategory",
                schema: "assets",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AssetMetaCategoryId = table.Column<int>(type: "int", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CategoryType = table.Column<int>(type: "int", nullable: false),
                    SubjectScope = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    DisplayName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssetCategory", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AssetCategory_AssetMetaCategory_AssetMetaCategoryId",
                        column: x => x.AssetMetaCategoryId,
                        principalSchema: "assets",
                        principalTable: "AssetMetaCategory",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CampaignMapGallery",
                schema: "mapgallery",
                columns: table => new
                {
                    CampaignMapGalleryId = table.Column<int>(type: "int", nullable: false),
                    CampaignMapGalleryIndexId = table.Column<int>(type: "int", nullable: false),
                    XCoord = table.Column<int>(type: "int", nullable: false),
                    YCoord = table.Column<int>(type: "int", nullable: false),
                    BiomeTypeId = table.Column<int>(type: "int", nullable: false),
                    CampaignMapGeographyTypeId = table.Column<int>(type: "int", nullable: false),
                    SouthRiver = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)0)
                        .Annotation("Relational:DefaultConstraintName", "DF_CampaignMapGallery_SouthRiver"),
                    EastRiver = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)0)
                        .Annotation("Relational:DefaultConstraintName", "DF_CampaignMapGallery_EastRiver")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignMapGallery", x => x.CampaignMapGalleryId);
                    table.ForeignKey(
                        name: "FK_CampaignMapGallery_CampaignBiomes_BiomeTypeId",
                        column: x => x.BiomeTypeId,
                        principalSchema: "map",
                        principalTable: "CampaignBiomes",
                        principalColumn: "BiomeTypeId");
                    table.ForeignKey(
                        name: "FK_CampaignMapGallery_CampaignGeography_CampaignMapGeographyTypeId",
                        column: x => x.CampaignMapGeographyTypeId,
                        principalSchema: "map",
                        principalTable: "CampaignGeography",
                        principalColumn: "CampaignMapGeographyTypeId");
                    table.ForeignKey(
                        name: "FK_CampaignMapGallery_CampaignMapGalleryIndex_CampaignMapGalleryIndexId",
                        column: x => x.CampaignMapGalleryIndexId,
                        principalSchema: "mapgallery",
                        principalTable: "CampaignMapGalleryIndex",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "CampaignMapStartPosition",
                schema: "mapgallery",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CampaignMapGalleryIndexId = table.Column<int>(type: "int", nullable: false),
                    XCoord = table.Column<int>(type: "int", nullable: false),
                    YCoord = table.Column<int>(type: "int", nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    LocationScore = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignMapStartPosition", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CampaignMapStartPosition_CampaignMapGalleryIndex_CampaignMapGalleryIndexId",
                        column: x => x.CampaignMapGalleryIndexId,
                        principalSchema: "mapgallery",
                        principalTable: "CampaignMapGalleryIndex",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "GameConfiguration",
                schema: "game",
                columns: table => new
                {
                    GameId = table.Column<int>(type: "int", nullable: false),
                    EmpireBaseResearchPoints = table.Column<int>(type: "int", nullable: false),
                    TechnologySpeedMultiplierPercent = table.Column<long>(type: "bigint", nullable: false),
                    TechnologyFuzzinessPercent = table.Column<long>(type: "bigint", nullable: false),
                    TechnologyCustomisation = table.Column<int>(type: "int", nullable: false),
                    ResearchOverflowEnabled = table.Column<bool>(type: "bit", nullable: false),
                    UnspentResearchPointsBehaviour = table.Column<int>(type: "int", nullable: false),
                    SetupOptions = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GameConfiguration", x => x.GameId);
                    table.ForeignKey(
                        name: "FK_GameConfiguration_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "MapResourceType",
                schema: "map",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    MapResourceCategoryId = table.Column<int>(type: "int", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IconPath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsRenewable = table.Column<bool>(type: "bit", nullable: false),
                    IsStratified = table.Column<bool>(type: "bit", nullable: false),
                    IsDistribution = table.Column<bool>(type: "bit", nullable: false),
                    IsWaterResource = table.Column<bool>(type: "bit", nullable: false),
                    ExtractionMethod = table.Column<int>(type: "int", nullable: false),
                    CaptureLikelihood = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: true),
                    RequiresResearchToExtract = table.Column<bool>(type: "bit", nullable: false),
                    IsLockedUntilTechnology = table.Column<bool>(type: "bit", nullable: false),
                    IsFoundOnSight = table.Column<bool>(type: "bit", nullable: false),
                    DiscoveryLikelihood = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    EstimationFuzzyFactorMin = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: true),
                    EstimationFuzzyFactorMax = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: true),
                    SurvivalRounds = table.Column<int>(type: "int", nullable: true),
                    ReseedLikelihood = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MapResourceType", x => x.Id);
                    table.CheckConstraint("CK_MapResourceType_DistributionIsRenewable", "[IsDistribution] = 0 OR [IsRenewable] = 1");
                    table.CheckConstraint("CK_MapResourceType_RenewableOrStratified", "[IsRenewable] = 0 OR [IsStratified] = 0");
                    table.ForeignKey(
                        name: "FK_MapResourceType_MapResourceCategory_MapResourceCategoryId",
                        column: x => x.MapResourceCategoryId,
                        principalSchema: "map",
                        principalTable: "MapResourceCategory",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BuildingStorageGrant",
                schema: "settlement",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BuildingId = table.Column<int>(type: "int", nullable: false),
                    StorageClassId = table.Column<int>(type: "int", nullable: true),
                    Capacity = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BuildingStorageGrant", x => x.Id);
                    table.CheckConstraint("CK_BuildingStorageGrant_Capacity", "[Capacity] > 0");
                    table.ForeignKey(
                        name: "FK_BuildingStorageGrant_Building_BuildingId",
                        column: x => x.BuildingId,
                        principalSchema: "settlement",
                        principalTable: "Building",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_BuildingStorageGrant_StorageClass_StorageClassId",
                        column: x => x.StorageClassId,
                        principalSchema: "assets",
                        principalTable: "StorageClass",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Tag",
                schema: "unitdesigns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    TagType = table.Column<int>(type: "int", nullable: false),
                    MovementDomain = table.Column<int>(type: "int", nullable: true),
                    LeadershipModel = table.Column<int>(type: "int", nullable: true),
                    UnledBaseSize = table.Column<int>(type: "int", nullable: true),
                    UnledDefaultSize = table.Column<int>(type: "int", nullable: true),
                    UnledMaxSize = table.Column<int>(type: "int", nullable: true),
                    SystemCreated = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tag", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Tag_TagType_TagType",
                        column: x => x.TagType,
                        principalSchema: "unitdesigns",
                        principalTable: "TagType",
                        principalColumn: "TagTypeId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TechnologyExperienceType",
                schema: "technology",
                columns: table => new
                {
                    TechnologyId = table.Column<int>(type: "int", nullable: false),
                    ExperienceTypeId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyExperienceType", x => new { x.TechnologyId, x.ExperienceTypeId });
                    table.ForeignKey(
                        name: "FK_TechnologyExperienceType_ExperienceType_ExperienceTypeId",
                        column: x => x.ExperienceTypeId,
                        principalSchema: "technology",
                        principalTable: "ExperienceType",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TechnologyExperienceType_Technology_TechnologyId",
                        column: x => x.TechnologyId,
                        principalSchema: "technology",
                        principalTable: "Technology",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TechnologyGrant",
                schema: "technology",
                columns: table => new
                {
                    TechnologyId = table.Column<int>(type: "int", nullable: false),
                    TargetType = table.Column<int>(type: "int", nullable: false),
                    TargetId = table.Column<int>(type: "int", nullable: false),
                    GrantEffect = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyGrant", x => new { x.TechnologyId, x.TargetType, x.TargetId });
                    table.ForeignKey(
                        name: "FK_TechnologyGrant_Technology_TechnologyId",
                        column: x => x.TechnologyId,
                        principalSchema: "technology",
                        principalTable: "Technology",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TechnologyOfficerRankGrant",
                schema: "technology",
                columns: table => new
                {
                    TechnologyId = table.Column<int>(type: "int", nullable: false),
                    MovementDomain = table.Column<int>(type: "int", nullable: false),
                    Level = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyOfficerRankGrant", x => new { x.TechnologyId, x.MovementDomain, x.Level });
                    table.ForeignKey(
                        name: "FK_TechnologyOfficerRankGrant_Technology_TechnologyId",
                        column: x => x.TechnologyId,
                        principalSchema: "technology",
                        principalTable: "Technology",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TechnologyPrerequisite",
                schema: "technology",
                columns: table => new
                {
                    TechnologyId = table.Column<int>(type: "int", nullable: false),
                    PrerequisiteTechnologyId = table.Column<int>(type: "int", nullable: false),
                    PrerequisiteKind = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyPrerequisite", x => new { x.TechnologyId, x.PrerequisiteTechnologyId });
                    table.CheckConstraint("CK_TechnologyPrerequisite_NotSelf", "[TechnologyId] <> [PrerequisiteTechnologyId]");
                    table.ForeignKey(
                        name: "FK_TechnologyPrerequisite_Technology_PrerequisiteTechnologyId",
                        column: x => x.PrerequisiteTechnologyId,
                        principalSchema: "technology",
                        principalTable: "Technology",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TechnologyPrerequisite_Technology_TechnologyId",
                        column: x => x.TechnologyId,
                        principalSchema: "technology",
                        principalTable: "Technology",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TechnologyRequirement",
                schema: "technology",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TechnologyId = table.Column<int>(type: "int", nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    RequiredCount = table.Column<int>(type: "int", nullable: false),
                    BiomeTypeId = table.Column<int>(type: "int", nullable: true),
                    CampaignMapGeographyTypeId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyRequirement", x => x.Id);
                    table.CheckConstraint("CK_TechnologyRequirement_RequiredCount", "[RequiredCount] >= 1");
                    table.ForeignKey(
                        name: "FK_TechnologyRequirement_CampaignBiome_BiomeTypeId",
                        column: x => x.BiomeTypeId,
                        principalSchema: "map",
                        principalTable: "CampaignBiomes",
                        principalColumn: "BiomeTypeId");
                    table.ForeignKey(
                        name: "FK_TechnologyRequirement_CampaignGeography_CampaignMapGeographyTypeId",
                        column: x => x.CampaignMapGeographyTypeId,
                        principalSchema: "map",
                        principalTable: "CampaignGeography",
                        principalColumn: "CampaignMapGeographyTypeId");
                    table.ForeignKey(
                        name: "FK_TechnologyRequirement_Technology_TechnologyId",
                        column: x => x.TechnologyId,
                        principalSchema: "technology",
                        principalTable: "Technology",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TechnologyYieldModifierGrant",
                schema: "technology",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TechnologyId = table.Column<int>(type: "int", nullable: false),
                    Resource = table.Column<int>(type: "int", nullable: false),
                    BiomeTypeId = table.Column<int>(type: "int", nullable: true),
                    FlatValue = table.Column<long>(type: "bigint", nullable: false),
                    PercentValue = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyYieldModifierGrant", x => x.Id);
                    table.CheckConstraint("CK_TechnologyYieldModifierGrant_HasValue", "[FlatValue] <> 0 OR [PercentValue] <> 0");
                    table.ForeignKey(
                        name: "FK_TechnologyYieldModifierGrant_CampaignBiome_BiomeTypeId",
                        column: x => x.BiomeTypeId,
                        principalSchema: "map",
                        principalTable: "CampaignBiomes",
                        principalColumn: "BiomeTypeId");
                    table.ForeignKey(
                        name: "FK_TechnologyYieldModifierGrant_Technology_TechnologyId",
                        column: x => x.TechnologyId,
                        principalSchema: "technology",
                        principalTable: "Technology",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ComponentSupersession",
                schema: "unitdesigns",
                columns: table => new
                {
                    PredecessorComponentId = table.Column<int>(type: "int", nullable: false),
                    SuccessorComponentId = table.Column<int>(type: "int", nullable: false),
                    IsRecommended = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ComponentSupersession", x => new { x.PredecessorComponentId, x.SuccessorComponentId });
                    table.ForeignKey(
                        name: "FK_ComponentSupersession_UnitComponent_PredecessorComponentId",
                        column: x => x.PredecessorComponentId,
                        principalSchema: "unitdesigns",
                        principalTable: "UnitComponent",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ComponentSupersession_UnitComponent_SuccessorComponentId",
                        column: x => x.SuccessorComponentId,
                        principalSchema: "unitdesigns",
                        principalTable: "UnitComponent",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "UnitComponentArmour",
                schema: "unitdesigns",
                columns: table => new
                {
                    UnitComponentId = table.Column<int>(type: "int", nullable: false),
                    ResistBurn = table.Column<long>(type: "bigint", nullable: false),
                    ResistCrush = table.Column<long>(type: "bigint", nullable: false),
                    ResistPierce = table.Column<long>(type: "bigint", nullable: false),
                    ResistPoison = table.Column<long>(type: "bigint", nullable: false),
                    ResistSlash = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnitComponentArmour", x => x.UnitComponentId);
                    table.ForeignKey(
                        name: "FK_UnitComponentArmour_UnitComponent_UnitComponentId",
                        column: x => x.UnitComponentId,
                        principalSchema: "unitdesigns",
                        principalTable: "UnitComponent",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "UnitComponentBody",
                schema: "unitdesigns",
                columns: table => new
                {
                    UnitComponentId = table.Column<int>(type: "int", nullable: false),
                    MovementDomain = table.Column<int>(type: "int", nullable: false),
                    MovementClass = table.Column<int>(type: "int", nullable: true),
                    CampaignMovementPoints = table.Column<long>(type: "bigint", nullable: false),
                    BattlefieldMovementPoints = table.Column<long>(type: "bigint", nullable: false),
                    Power = table.Column<long>(type: "bigint", nullable: false),
                    Hitpoints = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnitComponentBody", x => x.UnitComponentId);
                    table.ForeignKey(
                        name: "FK_UnitComponentBody_UnitComponent_UnitComponentId",
                        column: x => x.UnitComponentId,
                        principalSchema: "unitdesigns",
                        principalTable: "UnitComponent",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "UnitComponentSupplyRequirement",
                schema: "unitdesigns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UnitComponentId = table.Column<int>(type: "int", nullable: false),
                    SupplySetId = table.Column<int>(type: "int", nullable: false),
                    Quantity = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnitComponentSupplyRequirement", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UnitComponentSupplyRequirement_SupplySet_SupplySetId",
                        column: x => x.SupplySetId,
                        principalSchema: "assets",
                        principalTable: "SupplySet",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UnitComponentSupplyRequirement_UnitComponent_UnitComponentId",
                        column: x => x.UnitComponentId,
                        principalSchema: "unitdesigns",
                        principalTable: "UnitComponent",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "UnitComponentWeapon",
                schema: "unitdesigns",
                columns: table => new
                {
                    UnitComponentId = table.Column<int>(type: "int", nullable: false),
                    MinimumRange = table.Column<int>(type: "int", nullable: false),
                    MaximumRange = table.Column<int>(type: "int", nullable: false),
                    DualWield = table.Column<bool>(type: "bit", nullable: false),
                    Burn = table.Column<long>(type: "bigint", nullable: false),
                    Crush = table.Column<long>(type: "bigint", nullable: false),
                    Pierce = table.Column<long>(type: "bigint", nullable: false),
                    Poison = table.Column<long>(type: "bigint", nullable: false),
                    Slash = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnitComponentWeapon", x => x.UnitComponentId);
                    table.ForeignKey(
                        name: "FK_UnitComponentWeapon_UnitComponent_UnitComponentId",
                        column: x => x.UnitComponentId,
                        principalSchema: "unitdesigns",
                        principalTable: "UnitComponent",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Player",
                schema: "game",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: true),
                    RulerTitle = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    RulerName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, collation: "Latin1_General_CI_AS"),
                    RulerGender = table.Column<int>(type: "int", nullable: true),
                    FactionName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, collation: "Latin1_General_CI_AS"),
                    FactionColour = table.Column<string>(type: "nvarchar(9)", maxLength: 9, nullable: true),
                    RulerPortraitPath = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PeopleName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, collation: "Latin1_General_CI_AS"),
                    Demonym = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, collation: "Latin1_General_CI_AS"),
                    Language = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    CampaignOffsetId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Player", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Player_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Player_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RefreshSessions",
                schema: "auth",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    FamilyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TokenHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    PreviousTokenHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastRotatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RevokedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RevokedReason = table.Column<int>(type: "int", nullable: true),
                    GameId = table.Column<int>(type: "int", nullable: true),
                    PlayerId = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RefreshSessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RefreshSessions_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UserExternalLogins",
                schema: "auth",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    ProviderType = table.Column<int>(type: "int", nullable: false),
                    ProviderKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserExternalLogins", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserExternalLogins_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UserPermission",
                schema: "auth",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    Permission = table.Column<int>(type: "int", nullable: false),
                    GrantedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserPermission", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserPermission_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AssetGroup",
                schema: "assets",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    AssetCategoryId = table.Column<int>(type: "int", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssetGroup", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AssetGroup_AssetCategory_AssetCategoryId",
                        column: x => x.AssetCategoryId,
                        principalSchema: "assets",
                        principalTable: "AssetCategory",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MapResourceDistributionScenario",
                schema: "map",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MapResourceTypeId = table.Column<int>(type: "int", nullable: false),
                    ScenarioNumber = table.Column<int>(type: "int", nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MapResourceDistributionScenario", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MapResourceDistributionScenario_MapResourceType_MapResourceTypeId",
                        column: x => x.MapResourceTypeId,
                        principalSchema: "map",
                        principalTable: "MapResourceType",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MapResourceHabitat",
                schema: "map",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MapResourceTypeId = table.Column<int>(type: "int", nullable: false),
                    BiomeTypeId = table.Column<int>(type: "int", nullable: false),
                    CampaignMapGeographyTypeId = table.Column<int>(type: "int", nullable: true),
                    InitialQuantityMin = table.Column<long>(type: "bigint", nullable: true),
                    InitialQuantityMax = table.Column<long>(type: "bigint", nullable: true),
                    MaximumQuantity = table.Column<long>(type: "bigint", nullable: true),
                    GrowthPercentage = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: true),
                    SpreadLikelihood = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: true),
                    SpreadLimitMin = table.Column<int>(type: "int", nullable: true),
                    SpreadLimitMax = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MapResourceHabitat", x => x.Id);
                    table.CheckConstraint("CK_MapResourceHabitat_InitialQuantityRange", "[InitialQuantityMin] IS NULL OR ([InitialQuantityMin] >= 0 AND [InitialQuantityMax] >= [InitialQuantityMin])");
                    table.CheckConstraint("CK_MapResourceHabitat_SpreadLimitRange", "[SpreadLimitMin] IS NULL OR ([SpreadLimitMin] >= 0 AND [SpreadLimitMax] >= [SpreadLimitMin])");
                    table.ForeignKey(
                        name: "FK_MapResourceHabitat_CampaignBiome_BiomeTypeId",
                        column: x => x.BiomeTypeId,
                        principalSchema: "map",
                        principalTable: "CampaignBiomes",
                        principalColumn: "BiomeTypeId");
                    table.ForeignKey(
                        name: "FK_MapResourceHabitat_CampaignGeography_CampaignMapGeographyTypeId",
                        column: x => x.CampaignMapGeographyTypeId,
                        principalSchema: "map",
                        principalTable: "CampaignGeography",
                        principalColumn: "CampaignMapGeographyTypeId");
                    table.ForeignKey(
                        name: "FK_MapResourceHabitat_MapResourceType_MapResourceTypeId",
                        column: x => x.MapResourceTypeId,
                        principalSchema: "map",
                        principalTable: "MapResourceType",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TechnologyMapResourceYieldGrant",
                schema: "technology",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TechnologyId = table.Column<int>(type: "int", nullable: false),
                    MapResourceTypeId = table.Column<int>(type: "int", nullable: false),
                    BiomeTypeId = table.Column<int>(type: "int", nullable: true),
                    CampaignMapGeographyTypeId = table.Column<int>(type: "int", nullable: true),
                    MaximumBonus = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyMapResourceYieldGrant", x => x.Id);
                    table.CheckConstraint("CK_TechnologyMapResourceYieldGrant_MaximumBonus", "[MaximumBonus] > 0");
                    table.ForeignKey(
                        name: "FK_TechnologyMapResourceYieldGrant_CampaignBiome_BiomeTypeId",
                        column: x => x.BiomeTypeId,
                        principalSchema: "map",
                        principalTable: "CampaignBiomes",
                        principalColumn: "BiomeTypeId");
                    table.ForeignKey(
                        name: "FK_TechnologyMapResourceYieldGrant_CampaignGeography_CampaignMapGeographyTypeId",
                        column: x => x.CampaignMapGeographyTypeId,
                        principalSchema: "map",
                        principalTable: "CampaignGeography",
                        principalColumn: "CampaignMapGeographyTypeId");
                    table.ForeignKey(
                        name: "FK_TechnologyMapResourceYieldGrant_MapResourceType_MapResourceTypeId",
                        column: x => x.MapResourceTypeId,
                        principalSchema: "map",
                        principalTable: "MapResourceType",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TechnologyMapResourceYieldGrant_Technology_TechnologyId",
                        column: x => x.TechnologyId,
                        principalSchema: "technology",
                        principalTable: "Technology",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "UnitComponentTag",
                schema: "unitdesigns",
                columns: table => new
                {
                    UnitComponentId = table.Column<int>(type: "int", nullable: false),
                    TagId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnitComponentTag", x => new { x.UnitComponentId, x.TagId });
                    table.ForeignKey(
                        name: "FK_UnitComponentTag_Tag_TagId",
                        column: x => x.TagId,
                        principalSchema: "unitdesigns",
                        principalTable: "Tag",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UnitComponentTag_UnitComponent_UnitComponentId",
                        column: x => x.UnitComponentId,
                        principalSchema: "unitdesigns",
                        principalTable: "UnitComponent",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "UnitComponentSlot",
                schema: "unitdesigns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    UnitComponentBodyId = table.Column<int>(type: "int", nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    IsVisible = table.Column<bool>(type: "bit", nullable: false),
                    UIXPosition = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
                    UIYPosition = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnitComponentSlot", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UnitComponentSlot_UnitComponentBody_UnitComponentBodyId",
                        column: x => x.UnitComponentBodyId,
                        principalSchema: "unitdesigns",
                        principalTable: "UnitComponentBody",
                        principalColumn: "UnitComponentId");
                });

            migrationBuilder.CreateTable(
                name: "UnitComponentWeaponDomainModifier",
                schema: "unitdesigns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UnitComponentWeaponId = table.Column<int>(type: "int", nullable: false),
                    Domain = table.Column<int>(type: "int", nullable: false),
                    DamageMultiplier = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnitComponentWeaponDomainModifier", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UnitComponentWeaponDomainModifier_UnitComponentWeapon_UnitComponentWeaponId",
                        column: x => x.UnitComponentWeaponId,
                        principalSchema: "unitdesigns",
                        principalTable: "UnitComponentWeapon",
                        principalColumn: "UnitComponentId");
                });

            migrationBuilder.CreateTable(
                name: "Battle",
                schema: "battle",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    CampaignMapTileId = table.Column<int>(type: "int", nullable: false),
                    GlobalBattleName = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    CommencedAtRoundNumber = table.Column<int>(type: "int", nullable: false),
                    OriginalTileStatus = table.Column<int>(type: "int", nullable: false),
                    OriginalTileOwnerId = table.Column<int>(type: "int", nullable: true),
                    ConcludedAtRoundNumber = table.Column<int>(type: "int", nullable: true),
                    VictorId = table.Column<int>(type: "int", nullable: true),
                    MovementReplenishedOnRound = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Battle", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Battle_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Battle_Player_OriginalTileOwnerId",
                        column: x => x.OriginalTileOwnerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Battle_Player_VictorId",
                        column: x => x.VictorId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PendingExperienceAccrual",
                schema: "technology",
                columns: table => new
                {
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    ExperienceTypeId = table.Column<int>(type: "int", nullable: false),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    Points = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PendingExperienceAccrual", x => new { x.PlayerId, x.ExperienceTypeId });
                    table.CheckConstraint("CK_PendingExperienceAccrual_PointsNonNegative", "[Points] >= 0");
                    table.ForeignKey(
                        name: "FK_PendingExperienceAccrual_ExperienceType_ExperienceTypeId",
                        column: x => x.ExperienceTypeId,
                        principalSchema: "technology",
                        principalTable: "ExperienceType",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PendingExperienceAccrual_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerEdicts",
                schema: "game",
                columns: table => new
                {
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    ForceRation = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerEdicts", x => x.PlayerId);
                    table.CheckConstraint("CK_PlayerEdicts_ForceRation", "[ForceRation] IN (25, 50, 75, 100, 125)");
                    table.ForeignKey(
                        name: "FK_PlayerEdicts_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerExtractionModifier",
                schema: "game",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    SourceType = table.Column<int>(type: "int", nullable: false),
                    SourceId = table.Column<int>(type: "int", nullable: false),
                    ExtractionMethod = table.Column<int>(type: "int", nullable: true),
                    FlatValue = table.Column<long>(type: "bigint", nullable: false),
                    PercentValue = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerExtractionModifier", x => x.Id);
                    table.CheckConstraint("CK_PlayerExtractionModifier_HasValue", "[FlatValue] <> 0 OR [PercentValue] <> 0");
                    table.ForeignKey(
                        name: "FK_PlayerExtractionModifier_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerExtractionModifier_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerLabourModifier",
                schema: "game",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    SourceType = table.Column<int>(type: "int", nullable: false),
                    SourceId = table.Column<int>(type: "int", nullable: false),
                    BiomeTypeId = table.Column<int>(type: "int", nullable: true),
                    FlatValue = table.Column<long>(type: "bigint", nullable: false),
                    PercentValue = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerLabourModifier", x => x.Id);
                    table.CheckConstraint("CK_PlayerLabourModifier_HasValue", "[FlatValue] <> 0 OR [PercentValue] <> 0");
                    table.ForeignKey(
                        name: "FK_PlayerLabourModifier_CampaignBiome_BiomeTypeId",
                        column: x => x.BiomeTypeId,
                        principalSchema: "map",
                        principalTable: "CampaignBiomes",
                        principalColumn: "BiomeTypeId");
                    table.ForeignKey(
                        name: "FK_PlayerLabourModifier_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerLabourModifier_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerMapResourceModifier",
                schema: "game",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    SourceType = table.Column<int>(type: "int", nullable: false),
                    SourceId = table.Column<int>(type: "int", nullable: false),
                    MapResourceTypeId = table.Column<int>(type: "int", nullable: false),
                    Target = table.Column<int>(type: "int", nullable: false),
                    BiomeTypeId = table.Column<int>(type: "int", nullable: true),
                    CampaignMapGeographyTypeId = table.Column<int>(type: "int", nullable: true),
                    FlatValue = table.Column<long>(type: "bigint", nullable: false),
                    PercentValue = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerMapResourceModifier", x => x.Id);
                    table.CheckConstraint("CK_PlayerMapResourceModifier_HasValue", "[FlatValue] <> 0 OR [PercentValue] <> 0");
                    table.CheckConstraint("CK_PlayerMapResourceModifier_YieldBonusIsFlat", "[Target] <> 6 OR [PercentValue] = 0");
                    table.ForeignKey(
                        name: "FK_PlayerMapResourceModifier_CampaignBiome_BiomeTypeId",
                        column: x => x.BiomeTypeId,
                        principalSchema: "map",
                        principalTable: "CampaignBiomes",
                        principalColumn: "BiomeTypeId");
                    table.ForeignKey(
                        name: "FK_PlayerMapResourceModifier_CampaignGeography_CampaignMapGeographyTypeId",
                        column: x => x.CampaignMapGeographyTypeId,
                        principalSchema: "map",
                        principalTable: "CampaignGeography",
                        principalColumn: "CampaignMapGeographyTypeId");
                    table.ForeignKey(
                        name: "FK_PlayerMapResourceModifier_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerMapResourceModifier_MapResourceType_MapResourceTypeId",
                        column: x => x.MapResourceTypeId,
                        principalSchema: "map",
                        principalTable: "MapResourceType",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerMapResourceModifier_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerMapResourceTypeKnowledge",
                schema: "game",
                columns: table => new
                {
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    MapResourceTypeId = table.Column<int>(type: "int", nullable: false),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    FirstSeenOnRound = table.Column<int>(type: "int", nullable: true),
                    ResearchedOnRound = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerMapResourceTypeKnowledge", x => new { x.PlayerId, x.MapResourceTypeId });
                    table.ForeignKey(
                        name: "FK_PlayerMapResourceTypeKnowledge_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerMapResourceTypeKnowledge_MapResourceType_MapResourceTypeId",
                        column: x => x.MapResourceTypeId,
                        principalSchema: "map",
                        principalTable: "MapResourceType",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerMapResourceTypeKnowledge_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerOfficerRank",
                schema: "military",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    MovementDomain = table.Column<int>(type: "int", nullable: false),
                    Level = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    MaxSoldiers = table.Column<int>(type: "int", nullable: true),
                    MaxAttachedSpecialists = table.Column<int>(type: "int", nullable: false),
                    InUse = table.Column<bool>(type: "bit", nullable: false),
                    IsUnlocked = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerOfficerRank", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlayerOfficerRank_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerOrganisationStructure",
                schema: "military",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    TagId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerOrganisationStructure", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlayerOrganisationStructure_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerOrganisationStructure_Tag_TagId",
                        column: x => x.TagId,
                        principalSchema: "unitdesigns",
                        principalTable: "Tag",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PlayerRelationship",
                schema: "game",
                columns: table => new
                {
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    OtherPlayerId = table.Column<int>(type: "int", nullable: false),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    FirstContactRound = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerRelationship", x => new { x.PlayerId, x.OtherPlayerId });
                    table.ForeignKey(
                        name: "FK_PlayerRelationship_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerRelationship_Player_OtherPlayerId",
                        column: x => x.OtherPlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerRelationship_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerResearchModifier",
                schema: "technology",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    SourceType = table.Column<int>(type: "int", nullable: false),
                    SourceId = table.Column<int>(type: "int", nullable: false),
                    Bucket = table.Column<int>(type: "int", nullable: false),
                    FlatValue = table.Column<long>(type: "bigint", nullable: false),
                    PercentValue = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerResearchModifier", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlayerResearchModifier_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerResearchState",
                schema: "technology",
                columns: table => new
                {
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    CurrentTechnologyId = table.Column<int>(type: "int", nullable: true),
                    NextTechnologyId = table.Column<int>(type: "int", nullable: true),
                    UnspentDirectedPoints = table.Column<int>(type: "int", nullable: false),
                    UnspentDiffusionPoints = table.Column<int>(type: "int", nullable: false),
                    TechPointsPerPopulationSize = table.Column<int>(type: "int", nullable: false),
                    LastResearchGeneratedOnRound = table.Column<int>(type: "int", nullable: true),
                    LastResearchAppliedOnRound = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerResearchState", x => x.PlayerId);
                    table.CheckConstraint("CK_PlayerResearchState_TechPointsPerPopulationSizePositive", "[TechPointsPerPopulationSize] > 0");
                    table.ForeignKey(
                        name: "FK_PlayerResearchState_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerResearchState_Technology_CurrentTechnologyId",
                        column: x => x.CurrentTechnologyId,
                        principalSchema: "technology",
                        principalTable: "Technology",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerResearchState_Technology_NextTechnologyId",
                        column: x => x.NextTechnologyId,
                        principalSchema: "technology",
                        principalTable: "Technology",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerTechnology",
                schema: "technology",
                columns: table => new
                {
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    TechnologyId = table.Column<int>(type: "int", nullable: false),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    DirectedRequired = table.Column<int>(type: "int", nullable: true),
                    ExperienceRequired = table.Column<int>(type: "int", nullable: true),
                    DiffusionRequired = table.Column<int>(type: "int", nullable: true),
                    DirectedPoints = table.Column<int>(type: "int", nullable: false),
                    ExperiencePoints = table.Column<int>(type: "int", nullable: false),
                    DiffusionPoints = table.Column<int>(type: "int", nullable: false),
                    AcquisitionPaidOnRound = table.Column<int>(type: "int", nullable: true),
                    DiscoveredOnRound = table.Column<int>(type: "int", nullable: true),
                    DiscoveryMethod = table.Column<int>(type: "int", nullable: true),
                    DiscoveredFromPlayerId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerTechnology", x => new { x.PlayerId, x.TechnologyId });
                    table.CheckConstraint("CK_PlayerTechnology_AtLeastOneBucket", "[DirectedRequired] IS NOT NULL OR [ExperienceRequired] IS NOT NULL OR [DiffusionRequired] IS NOT NULL");
                    table.CheckConstraint("CK_PlayerTechnology_PointsNonNegative", "[DirectedPoints] >= 0 AND [ExperiencePoints] >= 0 AND [DiffusionPoints] >= 0");
                    table.CheckConstraint("CK_PlayerTechnology_StatusStamps", "([Status] IN (1, 2) AND [AcquisitionPaidOnRound] IS NULL AND [DiscoveredOnRound] IS NULL) OR ([Status] = 3 AND [AcquisitionPaidOnRound] IS NOT NULL AND [DiscoveredOnRound] IS NULL) OR ([Status] = 4 AND [DiscoveredOnRound] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_PlayerTechnology_Player_DiscoveredFromPlayerId",
                        column: x => x.DiscoveredFromPlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerTechnology_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerTechnology_Technology_TechnologyId",
                        column: x => x.TechnologyId,
                        principalSchema: "technology",
                        principalTable: "Technology",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerUnlockedAssetMetaCategory",
                schema: "assets",
                columns: table => new
                {
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    AssetMetaCategoryId = table.Column<int>(type: "int", nullable: false),
                    UnlockedOnRound = table.Column<int>(type: "int", nullable: false),
                    ObsoleteOnRound = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerUnlockedAssetMetaCategory", x => new { x.PlayerId, x.AssetMetaCategoryId });
                    table.ForeignKey(
                        name: "FK_PlayerUnlockedAssetMetaCategory_AssetMetaCategory_AssetMetaCategoryId",
                        column: x => x.AssetMetaCategoryId,
                        principalSchema: "assets",
                        principalTable: "AssetMetaCategory",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerUnlockedAssetMetaCategory_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerUnlockedBuilding",
                schema: "settlement",
                columns: table => new
                {
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    BuildingId = table.Column<int>(type: "int", nullable: false),
                    UnlockedOnRound = table.Column<int>(type: "int", nullable: false),
                    ObsoleteOnRound = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerUnlockedBuilding", x => new { x.PlayerId, x.BuildingId });
                    table.ForeignKey(
                        name: "FK_PlayerUnlockedBuilding_Building_BuildingId",
                        column: x => x.BuildingId,
                        principalSchema: "settlement",
                        principalTable: "Building",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerUnlockedBuilding_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerUnlockedComponent",
                schema: "unitdesigns",
                columns: table => new
                {
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    UnitComponentId = table.Column<int>(type: "int", nullable: false),
                    UnlockedOnTurn = table.Column<int>(type: "int", nullable: false),
                    ObsoleteOnTurn = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerUnlockedComponent", x => new { x.PlayerId, x.UnitComponentId });
                    table.ForeignKey(
                        name: "FK_PlayerUnlockedComponent_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerUnlockedComponent_UnitComponent_UnitComponentId",
                        column: x => x.UnitComponentId,
                        principalSchema: "unitdesigns",
                        principalTable: "UnitComponent",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerUnusedExperience",
                schema: "technology",
                columns: table => new
                {
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    ExperienceTypeId = table.Column<int>(type: "int", nullable: false),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    Points = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerUnusedExperience", x => new { x.PlayerId, x.ExperienceTypeId });
                    table.CheckConstraint("CK_PlayerUnusedExperience_PointsNonNegative", "[Points] >= 0");
                    table.ForeignKey(
                        name: "FK_PlayerUnusedExperience_ExperienceType_ExperienceTypeId",
                        column: x => x.ExperienceTypeId,
                        principalSchema: "technology",
                        principalTable: "ExperienceType",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerUnusedExperience_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerYieldModifier",
                schema: "game",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    SourceType = table.Column<int>(type: "int", nullable: false),
                    SourceId = table.Column<int>(type: "int", nullable: false),
                    Resource = table.Column<int>(type: "int", nullable: false),
                    BiomeTypeId = table.Column<int>(type: "int", nullable: true),
                    FlatValue = table.Column<long>(type: "bigint", nullable: false),
                    PercentValue = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerYieldModifier", x => x.Id);
                    table.CheckConstraint("CK_PlayerYieldModifier_HasValue", "[FlatValue] <> 0 OR [PercentValue] <> 0");
                    table.ForeignKey(
                        name: "FK_PlayerYieldModifier_CampaignBiome_BiomeTypeId",
                        column: x => x.BiomeTypeId,
                        principalSchema: "map",
                        principalTable: "CampaignBiomes",
                        principalColumn: "BiomeTypeId");
                    table.ForeignKey(
                        name: "FK_PlayerYieldModifier_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerYieldModifier_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "UnitDesigns",
                schema: "unitdesigns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: true),
                    PlayerId = table.Column<int>(type: "int", nullable: true),
                    DesignName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    IsTemplate = table.Column<bool>(type: "bit", nullable: false),
                    MapImagePath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnitDesigns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UnitDesigns_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UnitDesigns_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "UnitTemplate",
                schema: "unitdesigns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    DisplayName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    GameId = table.Column<int>(type: "int", nullable: true),
                    PlayerId = table.Column<int>(type: "int", nullable: true),
                    BodyComponentId = table.Column<int>(type: "int", nullable: false),
                    MapImagePath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnitTemplate", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UnitTemplate_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UnitTemplate_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UnitTemplate_UnitComponent_BodyComponentId",
                        column: x => x.BodyComponentId,
                        principalSchema: "unitdesigns",
                        principalTable: "UnitComponent",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Asset",
                schema: "assets",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IconPath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    IsGradedAsset = table.Column<bool>(type: "bit", nullable: false),
                    AssetGrade = table.Column<int>(type: "int", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    AssetMetaCategoryId = table.Column<int>(type: "int", nullable: false),
                    AssetGroupId = table.Column<int>(type: "int", nullable: true),
                    AssetCategoryId = table.Column<int>(type: "int", nullable: true),
                    NeverLuxury = table.Column<bool>(type: "bit", nullable: false),
                    IsNaturallyOccurring = table.Column<bool>(type: "bit", nullable: false),
                    CarryingWeight = table.Column<long>(type: "bigint", nullable: true),
                    StorageScope = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    StorageClassId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Asset", x => x.Id);
                    table.CheckConstraint("CK_Asset_GroupOrCategoryXor", "([AssetGroupId] IS NOT NULL AND [AssetCategoryId] IS NULL) OR ([AssetGroupId] IS NULL AND [AssetCategoryId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_Asset_AssetCategory_AssetCategoryId",
                        column: x => x.AssetCategoryId,
                        principalSchema: "assets",
                        principalTable: "AssetCategory",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Asset_AssetGroup_AssetGroupId",
                        column: x => x.AssetGroupId,
                        principalSchema: "assets",
                        principalTable: "AssetGroup",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Asset_AssetMetaCategory_AssetMetaCategoryId",
                        column: x => x.AssetMetaCategoryId,
                        principalSchema: "assets",
                        principalTable: "AssetMetaCategory",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Asset_StorageClass_StorageClassId",
                        column: x => x.StorageClassId,
                        principalSchema: "assets",
                        principalTable: "StorageClass",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "CampaignMapGalleryResource",
                schema: "mapgallery",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CampaignMapGalleryId = table.Column<int>(type: "int", nullable: false),
                    MapResourceTypeId = table.Column<int>(type: "int", nullable: false),
                    Slot = table.Column<byte>(type: "tinyint", nullable: false),
                    InitialQuantity = table.Column<long>(type: "bigint", nullable: true),
                    MapResourceDistributionScenarioId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignMapGalleryResource", x => x.Id);
                    table.CheckConstraint("CK_CampaignMapGalleryResource_InitialQuantityNonNegative", "[InitialQuantity] IS NULL OR [InitialQuantity] >= 0");
                    table.CheckConstraint("CK_CampaignMapGalleryResource_Slot", "[Slot] BETWEEN 1 AND 2");
                    table.ForeignKey(
                        name: "FK_CampaignMapGalleryResource_CampaignMapGallery_CampaignMapGalleryId",
                        column: x => x.CampaignMapGalleryId,
                        principalSchema: "mapgallery",
                        principalTable: "CampaignMapGallery",
                        principalColumn: "CampaignMapGalleryId");
                    table.ForeignKey(
                        name: "FK_CampaignMapGalleryResource_MapResourceDistributionScenario_ScenarioId",
                        column: x => x.MapResourceDistributionScenarioId,
                        principalSchema: "map",
                        principalTable: "MapResourceDistributionScenario",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_CampaignMapGalleryResource_MapResourceType_MapResourceTypeId",
                        column: x => x.MapResourceTypeId,
                        principalSchema: "map",
                        principalTable: "MapResourceType",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "MapResourceDistributionScenarioBiomeWeight",
                schema: "map",
                columns: table => new
                {
                    MapResourceDistributionScenarioId = table.Column<int>(type: "int", nullable: false),
                    BiomeTypeId = table.Column<int>(type: "int", nullable: false),
                    Weight = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MapResourceDistributionScenarioBiomeWeight", x => new { x.MapResourceDistributionScenarioId, x.BiomeTypeId });
                    table.CheckConstraint("CK_MapResourceDistributionScenarioBiomeWeight_WeightPositive", "[Weight] > 0");
                    table.ForeignKey(
                        name: "FK_MapResourceDistributionScenarioBiomeWeight_CampaignBiome_BiomeTypeId",
                        column: x => x.BiomeTypeId,
                        principalSchema: "map",
                        principalTable: "CampaignBiomes",
                        principalColumn: "BiomeTypeId");
                    table.ForeignKey(
                        name: "FK_MapResourceDistributionScenarioBiomeWeight_MapResourceDistributionScenario_ScenarioId",
                        column: x => x.MapResourceDistributionScenarioId,
                        principalSchema: "map",
                        principalTable: "MapResourceDistributionScenario",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UnitComponentSlotRule",
                schema: "unitdesigns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UnitComponentSlotId = table.Column<int>(type: "int", nullable: false),
                    RuleType = table.Column<int>(type: "int", nullable: false),
                    Operator = table.Column<int>(type: "int", nullable: false),
                    Value = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnitComponentSlotRule", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UnitComponentSlotRule_UnitComponentSlot_UnitComponentSlotId",
                        column: x => x.UnitComponentSlotId,
                        principalSchema: "unitdesigns",
                        principalTable: "UnitComponentSlot",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "BattleParticipant",
                schema: "battle",
                columns: table => new
                {
                    BattleId = table.Column<int>(type: "int", nullable: false),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    JoinedAtRoundNumber = table.Column<int>(type: "int", nullable: false),
                    IsStillInBattle = table.Column<bool>(type: "bit", nullable: false),
                    LeftAtRoundNumber = table.Column<int>(type: "int", nullable: true),
                    ExitReason = table.Column<int>(type: "int", nullable: false),
                    PlayerBattleName = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    HadSightAtCommencement = table.Column<bool>(type: "bit", nullable: false),
                    WasSupplied = table.Column<bool>(type: "bit", nullable: false),
                    IsSupplied = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BattleParticipant", x => new { x.BattleId, x.PlayerId });
                    table.ForeignKey(
                        name: "FK_BattleParticipant_Battle_BattleId",
                        column: x => x.BattleId,
                        principalSchema: "battle",
                        principalTable: "Battle",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_BattleParticipant_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TurnQueue",
                schema: "turns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    QueueType = table.Column<int>(type: "int", nullable: false),
                    BattleId = table.Column<int>(type: "int", nullable: true),
                    CurrentRoundNumber = table.Column<int>(type: "int", nullable: false),
                    CurrentTurnStartAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CurrentScheduledTurnEndAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CurrentActualTurnEndAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    IsCompleted = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TurnQueue", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TurnQueue_Battle_BattleId",
                        column: x => x.BattleId,
                        principalSchema: "battle",
                        principalTable: "Battle",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TurnQueue_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerOrganisationStructureTier",
                schema: "military",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StructureId = table.Column<int>(type: "int", nullable: false),
                    TierIndex = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NamePlural = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Multiplier = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerOrganisationStructureTier", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlayerOrganisationStructureTier_Structure_StructureId",
                        column: x => x.StructureId,
                        principalSchema: "military",
                        principalTable: "PlayerOrganisationStructure",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CompiledDesignStats",
                schema: "unitdesigns",
                columns: table => new
                {
                    UnitDesignId = table.Column<int>(type: "int", nullable: false),
                    SightRange = table.Column<int>(type: "int", nullable: false),
                    MovementPoints = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    ModifiersJson = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompiledDesignStats", x => x.UnitDesignId);
                    table.ForeignKey(
                        name: "FK_CompiledDesignStats_UnitDesigns_UnitDesignId",
                        column: x => x.UnitDesignId,
                        principalSchema: "unitdesigns",
                        principalTable: "UnitDesigns",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerUnitDesignStates",
                schema: "unitdesigns",
                columns: table => new
                {
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    UnitDesignId = table.Column<int>(type: "int", nullable: false),
                    IsUnlocked = table.Column<bool>(type: "bit", nullable: false),
                    HasBeenPrototyped = table.Column<bool>(type: "bit", nullable: false),
                    IsObsolete = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerUnitDesignStates", x => new { x.PlayerId, x.UnitDesignId });
                    table.ForeignKey(
                        name: "FK_PlayerUnitDesignStates_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerUnitDesignStates_UnitDesigns_UnitDesignId",
                        column: x => x.UnitDesignId,
                        principalSchema: "unitdesigns",
                        principalTable: "UnitDesigns",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "CompiledUnitTemplate",
                schema: "unitdesigns",
                columns: table => new
                {
                    UnitTemplateId = table.Column<int>(type: "int", nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    MapImagePath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    BodyComponentId = table.Column<int>(type: "int", nullable: false),
                    MovementDomain = table.Column<int>(type: "int", nullable: false),
                    MovementClass = table.Column<int>(type: "int", nullable: true),
                    OrganisationTagId = table.Column<int>(type: "int", nullable: true),
                    TotalWeight = table.Column<long>(type: "bigint", nullable: false),
                    CarryingCapacity = table.Column<long>(type: "bigint", nullable: false),
                    TotalSight = table.Column<long>(type: "bigint", nullable: false),
                    TotalDetection = table.Column<long>(type: "bigint", nullable: false),
                    TotalVisibility = table.Column<long>(type: "bigint", nullable: false),
                    CampaignMovementPoints = table.Column<long>(type: "bigint", nullable: false),
                    BattlefieldMovementPoints = table.Column<long>(type: "bigint", nullable: false),
                    Power = table.Column<long>(type: "bigint", nullable: false),
                    Hitpoints = table.Column<long>(type: "bigint", nullable: false),
                    CompiledOnTurn = table.Column<int>(type: "int", nullable: false),
                    FoodSupplySetId = table.Column<int>(type: "int", nullable: true),
                    FoodQuantity = table.Column<long>(type: "bigint", nullable: true),
                    FuelSupplySetId = table.Column<int>(type: "int", nullable: true),
                    FuelQuantity = table.Column<long>(type: "bigint", nullable: true),
                    RepairSupplySetId = table.Column<int>(type: "int", nullable: true),
                    RepairQuantity = table.Column<long>(type: "bigint", nullable: true),
                    AttackBurn = table.Column<long>(type: "bigint", nullable: false),
                    AttackCrush = table.Column<long>(type: "bigint", nullable: false),
                    AttackPierce = table.Column<long>(type: "bigint", nullable: false),
                    AttackPoison = table.Column<long>(type: "bigint", nullable: false),
                    AttackSlash = table.Column<long>(type: "bigint", nullable: false),
                    ResistBurn = table.Column<long>(type: "bigint", nullable: false),
                    ResistCrush = table.Column<long>(type: "bigint", nullable: false),
                    ResistPierce = table.Column<long>(type: "bigint", nullable: false),
                    ResistPoison = table.Column<long>(type: "bigint", nullable: false),
                    ResistSlash = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompiledUnitTemplate", x => x.UnitTemplateId);
                    table.ForeignKey(
                        name: "FK_CompiledUnitTemplate_Tag_OrganisationTagId",
                        column: x => x.OrganisationTagId,
                        principalSchema: "unitdesigns",
                        principalTable: "Tag",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_CompiledUnitTemplate_UnitTemplate_UnitTemplateId",
                        column: x => x.UnitTemplateId,
                        principalSchema: "unitdesigns",
                        principalTable: "UnitTemplate",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerUnlockedTemplate",
                schema: "unitdesigns",
                columns: table => new
                {
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    UnitTemplateId = table.Column<int>(type: "int", nullable: false),
                    UnlockedOnTurn = table.Column<int>(type: "int", nullable: false),
                    ObsoleteOnTurn = table.Column<int>(type: "int", nullable: true),
                    HasBeenPrototyped = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerUnlockedTemplate", x => new { x.PlayerId, x.UnitTemplateId });
                    table.ForeignKey(
                        name: "FK_PlayerUnlockedTemplate_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerUnlockedTemplate_UnitTemplate_UnitTemplateId",
                        column: x => x.UnitTemplateId,
                        principalSchema: "unitdesigns",
                        principalTable: "UnitTemplate",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TemplateSupersession",
                schema: "unitdesigns",
                columns: table => new
                {
                    PredecessorTemplateId = table.Column<int>(type: "int", nullable: false),
                    SuccessorTemplateId = table.Column<int>(type: "int", nullable: false),
                    IsRecommended = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TemplateSupersession", x => new { x.PredecessorTemplateId, x.SuccessorTemplateId });
                    table.ForeignKey(
                        name: "FK_TemplateSupersession_UnitTemplate_PredecessorTemplateId",
                        column: x => x.PredecessorTemplateId,
                        principalSchema: "unitdesigns",
                        principalTable: "UnitTemplate",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TemplateSupersession_UnitTemplate_SuccessorTemplateId",
                        column: x => x.SuccessorTemplateId,
                        principalSchema: "unitdesigns",
                        principalTable: "UnitTemplate",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "UnitTemplateComponent",
                schema: "unitdesigns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UnitTemplateId = table.Column<int>(type: "int", nullable: false),
                    UnitComponentSlotId = table.Column<int>(type: "int", nullable: false),
                    UnitComponentId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnitTemplateComponent", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UnitTemplateComponent_UnitComponentSlot_UnitComponentSlotId",
                        column: x => x.UnitComponentSlotId,
                        principalSchema: "unitdesigns",
                        principalTable: "UnitComponentSlot",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UnitTemplateComponent_UnitComponent_UnitComponentId",
                        column: x => x.UnitComponentId,
                        principalSchema: "unitdesigns",
                        principalTable: "UnitComponent",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UnitTemplateComponent_UnitTemplate_UnitTemplateId",
                        column: x => x.UnitTemplateId,
                        principalSchema: "unitdesigns",
                        principalTable: "UnitTemplate",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "MapResourceDistributionScenarioAmount",
                schema: "map",
                columns: table => new
                {
                    MapResourceDistributionScenarioId = table.Column<int>(type: "int", nullable: false),
                    AssetId = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MapResourceDistributionScenarioAmount", x => new { x.MapResourceDistributionScenarioId, x.AssetId });
                    table.CheckConstraint("CK_MapResourceDistributionScenarioAmount_AmountPositive", "[Amount] > 0");
                    table.ForeignKey(
                        name: "FK_MapResourceDistributionScenarioAmount_Asset_AssetId",
                        column: x => x.AssetId,
                        principalSchema: "assets",
                        principalTable: "Asset",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MapResourceDistributionScenarioAmount_MapResourceDistributionScenario_ScenarioId",
                        column: x => x.MapResourceDistributionScenarioId,
                        principalSchema: "map",
                        principalTable: "MapResourceDistributionScenario",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MapResourceTypeLayer",
                schema: "map",
                columns: table => new
                {
                    MapResourceTypeId = table.Column<int>(type: "int", nullable: false),
                    LayerNumber = table.Column<int>(type: "int", nullable: false),
                    AssetId = table.Column<int>(type: "int", nullable: false),
                    EmptyLikelihood = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    QuantityMin = table.Column<long>(type: "bigint", nullable: false),
                    QuantityMax = table.Column<long>(type: "bigint", nullable: false),
                    IsLockedUntilTechnology = table.Column<bool>(type: "bit", nullable: false),
                    DiscoveryLikelihood = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: true),
                    RequiredMineLevel = table.Column<int>(type: "int", nullable: true),
                    EstimationFuzzyFactorMin = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    EstimationFuzzyFactorMax = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MapResourceTypeLayer", x => new { x.MapResourceTypeId, x.LayerNumber });
                    table.CheckConstraint("CK_MapResourceTypeLayer_FuzzyFactorRange", "[EstimationFuzzyFactorMin] >= 0 AND [EstimationFuzzyFactorMax] >= [EstimationFuzzyFactorMin]");
                    table.CheckConstraint("CK_MapResourceTypeLayer_LayerNumberPositive", "[LayerNumber] >= 1");
                    table.CheckConstraint("CK_MapResourceTypeLayer_QuantityRange", "[QuantityMin] >= 0 AND [QuantityMax] >= [QuantityMin]");
                    table.ForeignKey(
                        name: "FK_MapResourceTypeLayer_Asset_AssetId",
                        column: x => x.AssetId,
                        principalSchema: "assets",
                        principalTable: "Asset",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MapResourceTypeLayer_MapResourceType_MapResourceTypeId",
                        column: x => x.MapResourceTypeId,
                        principalSchema: "map",
                        principalTable: "MapResourceType",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MapResourceTypeYield",
                schema: "map",
                columns: table => new
                {
                    MapResourceTypeId = table.Column<int>(type: "int", nullable: false),
                    AssetId = table.Column<int>(type: "int", nullable: false),
                    AmountPerUnit = table.Column<long>(type: "bigint", nullable: false),
                    IsEnabledByDefault = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MapResourceTypeYield", x => new { x.MapResourceTypeId, x.AssetId });
                    table.CheckConstraint("CK_MapResourceTypeYield_AmountPositive", "[AmountPerUnit] > 0");
                    table.ForeignKey(
                        name: "FK_MapResourceTypeYield_Asset_AssetId",
                        column: x => x.AssetId,
                        principalSchema: "assets",
                        principalTable: "Asset",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MapResourceTypeYield_MapResourceType_MapResourceTypeId",
                        column: x => x.MapResourceTypeId,
                        principalSchema: "map",
                        principalTable: "MapResourceType",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PlayerAssetRoundTotal",
                schema: "assets",
                columns: table => new
                {
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    RoundNumber = table.Column<int>(type: "int", nullable: false),
                    AssetId = table.Column<int>(type: "int", nullable: false),
                    GrandTotalQuantity = table.Column<long>(type: "bigint", nullable: false),
                    TotalWithoutReservesQuantity = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerAssetRoundTotal", x => new { x.PlayerId, x.RoundNumber, x.AssetId });
                    table.ForeignKey(
                        name: "FK_PlayerAssetRoundTotal_Asset_AssetId",
                        column: x => x.AssetId,
                        principalSchema: "assets",
                        principalTable: "Asset",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerAssetRoundTotal_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerAssetUsage",
                schema: "assets",
                columns: table => new
                {
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    RoundNumber = table.Column<int>(type: "int", nullable: false),
                    AssetId = table.Column<int>(type: "int", nullable: false),
                    UsedQuantity = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerAssetUsage", x => new { x.PlayerId, x.RoundNumber, x.AssetId });
                    table.ForeignKey(
                        name: "FK_PlayerAssetUsage_Asset_AssetId",
                        column: x => x.AssetId,
                        principalSchema: "assets",
                        principalTable: "Asset",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerAssetUsage_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerMapResourceSwitch",
                schema: "game",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    SourceType = table.Column<int>(type: "int", nullable: false),
                    SourceId = table.Column<int>(type: "int", nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    MapResourceTypeId = table.Column<int>(type: "int", nullable: false),
                    AssetId = table.Column<int>(type: "int", nullable: true),
                    LayerNumber = table.Column<int>(type: "int", nullable: true),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerMapResourceSwitch", x => x.Id);
                    table.CheckConstraint("CK_PlayerMapResourceSwitch_KindTarget", "([Kind] = 1 AND [AssetId] IS NULL AND [LayerNumber] IS NULL) OR ([Kind] = 2 AND [AssetId] IS NOT NULL AND [LayerNumber] IS NULL) OR ([Kind] = 3 AND [AssetId] IS NULL AND [LayerNumber] >= 1)");
                    table.ForeignKey(
                        name: "FK_PlayerMapResourceSwitch_Asset_AssetId",
                        column: x => x.AssetId,
                        principalSchema: "assets",
                        principalTable: "Asset",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerMapResourceSwitch_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerMapResourceSwitch_MapResourceType_MapResourceTypeId",
                        column: x => x.MapResourceTypeId,
                        principalSchema: "map",
                        principalTable: "MapResourceType",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerMapResourceSwitch_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerPopulationRation",
                schema: "assets",
                columns: table => new
                {
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    AssetId = table.Column<int>(type: "int", nullable: false),
                    NationalityPlayerId = table.Column<int>(type: "int", nullable: false),
                    Ration = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerPopulationRation", x => new { x.PlayerId, x.AssetId, x.NationalityPlayerId });
                    table.CheckConstraint("CK_PlayerPopulationRation_Ration", "[Ration] IN (25, 50, 75, 100, 125)");
                    table.ForeignKey(
                        name: "FK_PlayerPopulationRation_Asset_AssetId",
                        column: x => x.AssetId,
                        principalSchema: "assets",
                        principalTable: "Asset",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerPopulationRation_Player_NationalityPlayerId",
                        column: x => x.NationalityPlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerPopulationRation_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerStrategicReservePolicy",
                schema: "assets",
                columns: table => new
                {
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    AssetId = table.Column<int>(type: "int", nullable: false),
                    TargetQuantity = table.Column<long>(type: "bigint", nullable: false),
                    DiversionPercent = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerStrategicReservePolicy", x => new { x.PlayerId, x.AssetId });
                    table.CheckConstraint("CK_PlayerStrategicReservePolicy_DiversionPercent", "[DiversionPercent] >= 0 AND [DiversionPercent] <= 100");
                    table.ForeignKey(
                        name: "FK_PlayerStrategicReservePolicy_Asset_AssetId",
                        column: x => x.AssetId,
                        principalSchema: "assets",
                        principalTable: "Asset",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerStrategicReservePolicy_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerUnlockedAsset",
                schema: "assets",
                columns: table => new
                {
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    AssetId = table.Column<int>(type: "int", nullable: false),
                    UnlockedOnRound = table.Column<int>(type: "int", nullable: false),
                    ObsoleteOnRound = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerUnlockedAsset", x => new { x.PlayerId, x.AssetId });
                    table.ForeignKey(
                        name: "FK_PlayerUnlockedAsset_Asset_AssetId",
                        column: x => x.AssetId,
                        principalSchema: "assets",
                        principalTable: "Asset",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerUnlockedAsset_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "SupplySetAsset",
                schema: "assets",
                columns: table => new
                {
                    SupplySetId = table.Column<int>(type: "int", nullable: false),
                    AssetId = table.Column<int>(type: "int", nullable: false),
                    AmountPerUnit = table.Column<long>(type: "bigint", nullable: false),
                    RandomWeighting = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplySetAsset", x => new { x.SupplySetId, x.AssetId });
                    table.ForeignKey(
                        name: "FK_SupplySetAsset_Asset_AssetId",
                        column: x => x.AssetId,
                        principalSchema: "assets",
                        principalTable: "Asset",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_SupplySetAsset_SupplySet_SupplySetId",
                        column: x => x.SupplySetId,
                        principalSchema: "assets",
                        principalTable: "SupplySet",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TechnologyAcquisitionCost",
                schema: "technology",
                columns: table => new
                {
                    TechnologyId = table.Column<int>(type: "int", nullable: false),
                    AssetId = table.Column<int>(type: "int", nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyAcquisitionCost", x => new { x.TechnologyId, x.AssetId });
                    table.CheckConstraint("CK_TechnologyAcquisitionCost_QuantityPositive", "[Quantity] > 0");
                    table.ForeignKey(
                        name: "FK_TechnologyAcquisitionCost_Asset_AssetId",
                        column: x => x.AssetId,
                        principalSchema: "assets",
                        principalTable: "Asset",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TechnologyAcquisitionCost_Technology_TechnologyId",
                        column: x => x.TechnologyId,
                        principalSchema: "technology",
                        principalTable: "Technology",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "UnitComponentWeaponAmmunition",
                schema: "unitdesigns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UnitComponentWeaponId = table.Column<int>(type: "int", nullable: false),
                    AssetId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnitComponentWeaponAmmunition", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UnitComponentWeaponAmmunition_Asset_AssetId",
                        column: x => x.AssetId,
                        principalSchema: "assets",
                        principalTable: "Asset",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UnitComponentWeaponAmmunition_UnitComponentWeapon_UnitComponentWeaponId",
                        column: x => x.UnitComponentWeaponId,
                        principalSchema: "unitdesigns",
                        principalTable: "UnitComponentWeapon",
                        principalColumn: "UnitComponentId");
                });

            migrationBuilder.CreateTable(
                name: "PlayerTurn",
                schema: "turns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TurnQueueId = table.Column<int>(type: "int", nullable: false),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    RoundNumber = table.Column<int>(type: "int", nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EndedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LastAllocatedSequence = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerTurn", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlayerTurn_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerTurn_TurnQueue_TurnQueueId",
                        column: x => x.TurnQueueId,
                        principalSchema: "turns",
                        principalTable: "TurnQueue",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TurnQueueParticipant",
                schema: "turns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TurnQueueId = table.Column<int>(type: "int", nullable: false),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    TurnOrder = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    IsActiveInLane = table.Column<bool>(type: "bit", nullable: false),
                    LastCompletedRoundNumber = table.Column<int>(type: "int", nullable: true),
                    LastTurnStartedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LastTurnEndedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TurnQueueParticipant", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TurnQueueParticipant_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TurnQueueParticipant_TurnQueue_TurnQueueId",
                        column: x => x.TurnQueueId,
                        principalSchema: "turns",
                        principalTable: "TurnQueue",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "CompiledUnitTemplateCapability",
                schema: "unitdesigns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompiledUnitTemplateId = table.Column<int>(type: "int", nullable: false),
                    TagCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompiledUnitTemplateCapability", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CompiledUnitTemplateCapability_CompiledUnitTemplate_CompiledUnitTemplateId",
                        column: x => x.CompiledUnitTemplateId,
                        principalSchema: "unitdesigns",
                        principalTable: "CompiledUnitTemplate",
                        principalColumn: "UnitTemplateId");
                });

            migrationBuilder.CreateTable(
                name: "CompiledUnitTemplateComponent",
                schema: "unitdesigns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompiledUnitTemplateId = table.Column<int>(type: "int", nullable: false),
                    UnitComponentSlotId = table.Column<int>(type: "int", nullable: true),
                    UnitComponentId = table.Column<int>(type: "int", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ComponentType = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompiledUnitTemplateComponent", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CompiledUnitTemplateComponent_CompiledUnitTemplate_CompiledUnitTemplateId",
                        column: x => x.CompiledUnitTemplateId,
                        principalSchema: "unitdesigns",
                        principalTable: "CompiledUnitTemplate",
                        principalColumn: "UnitTemplateId");
                });

            migrationBuilder.CreateTable(
                name: "BattleMovementWitness",
                schema: "battle",
                columns: table => new
                {
                    PlayerTurnId = table.Column<int>(type: "int", nullable: false),
                    TurnSequence = table.Column<int>(type: "int", nullable: false),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    SawFrom = table.Column<bool>(type: "bit", nullable: false),
                    SawTo = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BattleMovementWitness", x => new { x.PlayerTurnId, x.TurnSequence, x.PlayerId });
                    table.CheckConstraint("CK_BattleMovementWitness_SawEitherEnd", "[SawFrom] = 1 OR [SawTo] = 1");
                    table.ForeignKey(
                        name: "FK_BattleMovementWitness_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_BattleMovementWitness_PlayerTurn_PlayerTurnId",
                        column: x => x.PlayerTurnId,
                        principalSchema: "turns",
                        principalTable: "PlayerTurn",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_BattleMovementWitness_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerSpottedForce",
                schema: "game",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    UnitInstanceId = table.Column<int>(type: "int", nullable: true),
                    CommandId = table.Column<int>(type: "int", nullable: true),
                    SpottedAtRound = table.Column<int>(type: "int", nullable: false),
                    SpottedOnPlayerTurnId = table.Column<int>(type: "int", nullable: true),
                    SpottedAtTurnSequence = table.Column<int>(type: "int", nullable: false),
                    AnsweredAtRound = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerSpottedForce", x => x.Id);
                    table.CheckConstraint("CK_PlayerSpottedForce_OneSubject", "([UnitInstanceId] IS NOT NULL AND [CommandId] IS NULL) OR ([UnitInstanceId] IS NULL AND [CommandId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_PlayerSpottedForce_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerSpottedForce_PlayerTurn_SpottedOnPlayerTurnId",
                        column: x => x.SpottedOnPlayerTurnId,
                        principalSchema: "turns",
                        principalTable: "PlayerTurn",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerSpottedForce_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ResearchHistory",
                schema: "technology",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    PlayerTurnId = table.Column<int>(type: "int", nullable: true),
                    RoundNumber = table.Column<int>(type: "int", nullable: false),
                    Bucket = table.Column<int>(type: "int", nullable: false),
                    Generated = table.Column<int>(type: "int", nullable: false),
                    Spent = table.Column<int>(type: "int", nullable: false),
                    Overflowed = table.Column<int>(type: "int", nullable: false),
                    Lost = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResearchHistory", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ResearchHistory_PlayerTurn_PlayerTurnId",
                        column: x => x.PlayerTurnId,
                        principalSchema: "turns",
                        principalTable: "PlayerTurn",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ResearchHistory_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "AssetBank",
                schema: "assets",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    SettlementId = table.Column<int>(type: "int", nullable: true),
                    UnitInstanceId = table.Column<int>(type: "int", nullable: true),
                    NetworkKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssetBank", x => x.Id);
                    table.CheckConstraint("CK_AssetBank_KindTargetXor", "([Kind] = 1 AND [SettlementId] IS NOT NULL AND [UnitInstanceId] IS NULL) OR ([Kind] = 2 AND [UnitInstanceId] IS NOT NULL AND [SettlementId] IS NULL)");
                    table.ForeignKey(
                        name: "FK_AssetBank_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "AssetBankBalance",
                schema: "assets",
                columns: table => new
                {
                    AssetBankId = table.Column<int>(type: "int", nullable: false),
                    AssetId = table.Column<int>(type: "int", nullable: false),
                    Quantity = table.Column<long>(type: "bigint", nullable: false),
                    ReservedQuantity = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssetBankBalance", x => new { x.AssetBankId, x.AssetId });
                    table.ForeignKey(
                        name: "FK_AssetBankBalance_AssetBank_AssetBankId",
                        column: x => x.AssetBankId,
                        principalSchema: "assets",
                        principalTable: "AssetBank",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_AssetBankBalance_Asset_AssetId",
                        column: x => x.AssetId,
                        principalSchema: "assets",
                        principalTable: "Asset",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PopulationSegment",
                schema: "assets",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AssetBankId = table.Column<int>(type: "int", nullable: false),
                    AssetId = table.Column<int>(type: "int", nullable: false),
                    NationalityPlayerId = table.Column<int>(type: "int", nullable: false),
                    ControlledSinceRound = table.Column<int>(type: "int", nullable: true),
                    HealthyCount = table.Column<int>(type: "int", nullable: false),
                    SickCount = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PopulationSegment", x => x.Id);
                    table.CheckConstraint("CK_PopulationSegment_CountsNonNegative", "[HealthyCount] >= 0 AND [SickCount] >= 0");
                    table.ForeignKey(
                        name: "FK_PopulationSegment_AssetBank_AssetBankId",
                        column: x => x.AssetBankId,
                        principalSchema: "assets",
                        principalTable: "AssetBank",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PopulationSegment_Asset_AssetId",
                        column: x => x.AssetId,
                        principalSchema: "assets",
                        principalTable: "Asset",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PopulationSegment_Player_NationalityPlayerId",
                        column: x => x.NationalityPlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "BattleHistory",
                schema: "battle",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    BattleId = table.Column<int>(type: "int", nullable: false),
                    EventType = table.Column<int>(type: "int", nullable: false),
                    ParticipantPlayerId = table.Column<int>(type: "int", nullable: true),
                    ExitReason = table.Column<int>(type: "int", nullable: true),
                    TroopsLost = table.Column<int>(type: "int", nullable: true),
                    GroundHeldByPlayerId = table.Column<int>(type: "int", nullable: true),
                    CampaignMapTileId = table.Column<int>(type: "int", nullable: false),
                    PlayerTurnId = table.Column<int>(type: "int", nullable: false),
                    TurnSequence = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BattleHistory", x => x.Id);
                    table.CheckConstraint("CK_BattleHistory_ExitReasonOnlyWhenParticipantLeft", "([EventType] = 3 AND [ExitReason] IS NOT NULL) OR ([EventType] <> 3 AND [ExitReason] IS NULL)");
                    table.CheckConstraint("CK_BattleHistory_GroundHeldOnlyWhenConcluded", "[EventType] = 4 OR [GroundHeldByPlayerId] IS NULL");
                    table.CheckConstraint("CK_BattleHistory_ParticipantOnlyOnParticipantEvents", "([EventType] IN (2, 3) AND [ParticipantPlayerId] IS NOT NULL) OR ([EventType] NOT IN (2, 3) AND [ParticipantPlayerId] IS NULL)");
                    table.CheckConstraint("CK_BattleHistory_TroopsLostNotNegative", "[TroopsLost] IS NULL OR [TroopsLost] >= 0");
                    table.CheckConstraint("CK_BattleHistory_TroopsLostOnlyWhenParticipantLeft", "([EventType] = 3 AND [TroopsLost] IS NOT NULL) OR ([EventType] <> 3 AND [TroopsLost] IS NULL)");
                    table.ForeignKey(
                        name: "FK_BattleHistory_Battle_BattleId",
                        column: x => x.BattleId,
                        principalSchema: "battle",
                        principalTable: "Battle",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_BattleHistory_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_BattleHistory_PlayerTurn_PlayerTurnId",
                        column: x => x.PlayerTurnId,
                        principalSchema: "turns",
                        principalTable: "PlayerTurn",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_BattleHistory_Player_GroundHeldByPlayerId",
                        column: x => x.GroundHeldByPlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_BattleHistory_Player_ParticipantPlayerId",
                        column: x => x.ParticipantPlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "BattleMap",
                schema: "battle",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    BattleMapIndexId = table.Column<int>(type: "int", nullable: false),
                    XCoord = table.Column<int>(type: "int", nullable: false),
                    YCoord = table.Column<int>(type: "int", nullable: false),
                    AltitudeLevel = table.Column<int>(type: "int", nullable: false),
                    BiomeTypeId = table.Column<int>(type: "int", nullable: false),
                    BattleMapBiomeTypeId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BattleMap", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BattleMap_BattleMapBiomes_BattleMapBiomeTypeId",
                        column: x => x.BattleMapBiomeTypeId,
                        principalSchema: "map",
                        principalTable: "BattleMapBiomes",
                        principalColumn: "BattleMapBiomeTypeId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_BattleMap_CampaignBiomes_BiomeTypeId",
                        column: x => x.BiomeTypeId,
                        principalSchema: "map",
                        principalTable: "CampaignBiomes",
                        principalColumn: "BiomeTypeId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BattleMovementHistory",
                schema: "battle",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    BattleId = table.Column<int>(type: "int", nullable: false),
                    BattleUnitId = table.Column<int>(type: "int", nullable: false),
                    UnitInstanceId = table.Column<int>(type: "int", nullable: false),
                    CommandId = table.Column<int>(type: "int", nullable: true),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    UnitTemplateId = table.Column<int>(type: "int", nullable: false),
                    FromBattleMapTileId = table.Column<int>(type: "int", nullable: false),
                    ToBattleMapTileId = table.Column<int>(type: "int", nullable: false),
                    PlayerTurnId = table.Column<int>(type: "int", nullable: false),
                    TurnSequence = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BattleMovementHistory", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BattleMovementHistory_BattleMap_FromBattleMapTileId",
                        column: x => x.FromBattleMapTileId,
                        principalSchema: "battle",
                        principalTable: "BattleMap",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_BattleMovementHistory_BattleMap_ToBattleMapTileId",
                        column: x => x.ToBattleMapTileId,
                        principalSchema: "battle",
                        principalTable: "BattleMap",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_BattleMovementHistory_Battle_BattleId",
                        column: x => x.BattleId,
                        principalSchema: "battle",
                        principalTable: "Battle",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_BattleMovementHistory_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_BattleMovementHistory_PlayerTurn_PlayerTurnId",
                        column: x => x.PlayerTurnId,
                        principalSchema: "turns",
                        principalTable: "PlayerTurn",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_BattleMovementHistory_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_BattleMovementHistory_UnitTemplate_UnitTemplateId",
                        column: x => x.UnitTemplateId,
                        principalSchema: "unitdesigns",
                        principalTable: "UnitTemplate",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "BattleMapIndex",
                schema: "battle",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CampaignMapId = table.Column<int>(type: "int", nullable: false),
                    BattleMapOffsetId = table.Column<int>(type: "int", nullable: false),
                    GenerationStatus = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ErrorMessage = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BattleMapIndex", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PlayerBattleMap",
                schema: "game",
                columns: table => new
                {
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    BattleMapId = table.Column<int>(type: "int", nullable: false),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    BattleMapIndexId = table.Column<int>(type: "int", nullable: false),
                    XCoord = table.Column<int>(type: "int", nullable: false),
                    YCoord = table.Column<int>(type: "int", nullable: false),
                    BiomeTypeId = table.Column<int>(type: "int", nullable: false),
                    BattleMapBiomeTypeId = table.Column<int>(type: "int", nullable: false),
                    AltitudeLevel = table.Column<int>(type: "int", nullable: true),
                    FirstSeenOnTurnId = table.Column<int>(type: "int", nullable: true),
                    LastSeenOnTurnId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerBattleMap", x => new { x.PlayerId, x.BattleMapId });
                    table.ForeignKey(
                        name: "FK_PlayerBattleMap_BattleMapBiome_BattleMapBiomeTypeId",
                        column: x => x.BattleMapBiomeTypeId,
                        principalSchema: "map",
                        principalTable: "BattleMapBiomes",
                        principalColumn: "BattleMapBiomeTypeId");
                    table.ForeignKey(
                        name: "FK_PlayerBattleMap_BattleMapIndex_BattleMapIndexId",
                        column: x => x.BattleMapIndexId,
                        principalSchema: "battle",
                        principalTable: "BattleMapIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerBattleMap_BattleMap_BattleMapId",
                        column: x => x.BattleMapId,
                        principalSchema: "battle",
                        principalTable: "BattleMap",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerBattleMap_CampaignBiome_BiomeTypeId",
                        column: x => x.BiomeTypeId,
                        principalSchema: "map",
                        principalTable: "CampaignBiomes",
                        principalColumn: "BiomeTypeId");
                    table.ForeignKey(
                        name: "FK_PlayerBattleMap_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerBattleMap_PlayerTurn_FirstSeenOnTurnId",
                        column: x => x.FirstSeenOnTurnId,
                        principalSchema: "turns",
                        principalTable: "PlayerTurn",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerBattleMap_PlayerTurn_LastSeenOnTurnId",
                        column: x => x.LastSeenOnTurnId,
                        principalSchema: "turns",
                        principalTable: "PlayerTurn",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerBattleMap_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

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
                });

            migrationBuilder.CreateTable(
                name: "CampaignMap",
                schema: "game",
                columns: table => new
                {
                    CampaignMapId = table.Column<int>(type: "int", nullable: false),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    XCoord = table.Column<int>(type: "int", nullable: false),
                    YCoord = table.Column<int>(type: "int", nullable: false),
                    FirstSeenOnTurnId = table.Column<int>(type: "int", nullable: true),
                    FirstSeenByPlayerId = table.Column<int>(type: "int", nullable: true),
                    LastVisitedOnTurnId = table.Column<int>(type: "int", nullable: true),
                    LastVisitedByPlayerId = table.Column<int>(type: "int", nullable: true),
                    OwnedByPlayerId = table.Column<int>(type: "int", nullable: true),
                    OwnedBySettlementId = table.Column<int>(type: "int", nullable: true),
                    OccupiedByPlayerId = table.Column<int>(type: "int", nullable: true),
                    OccupiedSinceTurnId = table.Column<int>(type: "int", nullable: true),
                    LastOwnedByPlayerId = table.Column<int>(type: "int", nullable: true),
                    AbandonedOnTurnId = table.Column<int>(type: "int", nullable: true),
                    RebellionPercentRemaining = table.Column<int>(type: "int", nullable: true),
                    HasClaims = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                        .Annotation("Relational:DefaultConstraintName", "DF_CampaignMap_HasClaims"),
                    BiomeTypeId = table.Column<int>(type: "int", nullable: false),
                    CampaignMapGeographyTypeId = table.Column<int>(type: "int", nullable: false),
                    SouthRiver = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)0)
                        .Annotation("Relational:DefaultConstraintName", "DF_CampaignMap_SouthRiver"),
                    EastRiver = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)0)
                        .Annotation("Relational:DefaultConstraintName", "DF_CampaignMap_EastRiver")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignMap", x => x.CampaignMapId);
                    table.CheckConstraint("CK_CampaignMap_RebellionPercentRemaining", "[RebellionPercentRemaining] IS NULL OR [RebellionPercentRemaining] BETWEEN 1 AND 100");
                    table.ForeignKey(
                        name: "FK_CampaignMap_CampaignBiomes_BiomeTypeId",
                        column: x => x.BiomeTypeId,
                        principalSchema: "map",
                        principalTable: "CampaignBiomes",
                        principalColumn: "BiomeTypeId");
                    table.ForeignKey(
                        name: "FK_CampaignMap_CampaignGeography_CampaignMapGeographyTypeId",
                        column: x => x.CampaignMapGeographyTypeId,
                        principalSchema: "map",
                        principalTable: "CampaignGeography",
                        principalColumn: "CampaignMapGeographyTypeId");
                    table.ForeignKey(
                        name: "FK_CampaignMap_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_CampaignMap_Player_FirstSeenByPlayerId",
                        column: x => x.FirstSeenByPlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_CampaignMap_Player_LastOwnedByPlayerId",
                        column: x => x.LastOwnedByPlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_CampaignMap_Player_LastVisitedByPlayerId",
                        column: x => x.LastVisitedByPlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_CampaignMap_Player_OccupiedByPlayerId",
                        column: x => x.OccupiedByPlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_CampaignMap_Player_OwnedByPlayerId",
                        column: x => x.OwnedByPlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "CampaignMapClaim",
                schema: "game",
                columns: table => new
                {
                    CampaignMapId = table.Column<int>(type: "int", nullable: false),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    GameId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignMapClaim", x => new { x.CampaignMapId, x.PlayerId });
                    table.ForeignKey(
                        name: "FK_CampaignMapClaim_CampaignMap_CampaignMapId",
                        column: x => x.CampaignMapId,
                        principalSchema: "game",
                        principalTable: "CampaignMap",
                        principalColumn: "CampaignMapId");
                    table.ForeignKey(
                        name: "FK_CampaignMapClaim_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_CampaignMapClaim_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "CampaignMapDepletion",
                schema: "game",
                columns: table => new
                {
                    CampaignMapId = table.Column<int>(type: "int", nullable: false),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    ForageTaken = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    HuntTaken = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    FishTaken = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    FodderTaken = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    FedOnRound = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignMapDepletion", x => x.CampaignMapId);
                    table.CheckConstraint("CK_CampaignMapDepletion_TakenNonNegative", "[ForageTaken] >= 0 AND [HuntTaken] >= 0 AND [FishTaken] >= 0 AND [FodderTaken] >= 0");
                    table.ForeignKey(
                        name: "FK_CampaignMapDepletion_CampaignMap_CampaignMapId",
                        column: x => x.CampaignMapId,
                        principalSchema: "game",
                        principalTable: "CampaignMap",
                        principalColumn: "CampaignMapId");
                    table.ForeignKey(
                        name: "FK_CampaignMapDepletion_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Commands",
                schema: "units",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    OwnerPlayerId = table.Column<int>(type: "int", nullable: false),
                    CampaignMapTileId = table.Column<int>(type: "int", nullable: false),
                    BattleMapTileId = table.Column<int>(type: "int", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Commands", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Commands_CampaignMap_CampaignMapTileId",
                        column: x => x.CampaignMapTileId,
                        principalSchema: "game",
                        principalTable: "CampaignMap",
                        principalColumn: "CampaignMapId");
                    table.ForeignKey(
                        name: "FK_Commands_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Commands_Player_OwnerPlayerId",
                        column: x => x.OwnerPlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "MapResourceInstance",
                schema: "game",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    CampaignMapId = table.Column<int>(type: "int", nullable: false),
                    MapResourceTypeId = table.Column<int>(type: "int", nullable: false),
                    Slot = table.Column<byte>(type: "tinyint", nullable: false),
                    Quantity = table.Column<long>(type: "bigint", nullable: true),
                    FirstWorkedQuantity = table.Column<long>(type: "bigint", nullable: true),
                    SpreadLimit = table.Column<int>(type: "int", nullable: true),
                    DormantSinceRound = table.Column<int>(type: "int", nullable: true),
                    EstimationFuzzyFactor = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: true),
                    MapResourceDistributionScenarioId = table.Column<int>(type: "int", nullable: true),
                    CreatedOnRound = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MapResourceInstance", x => x.Id);
                    table.CheckConstraint("CK_MapResourceInstance_FirstWorkedQuantityPositive", "[FirstWorkedQuantity] IS NULL OR [FirstWorkedQuantity] > 0");
                    table.CheckConstraint("CK_MapResourceInstance_QuantityNonNegative", "[Quantity] IS NULL OR [Quantity] >= 0");
                    table.CheckConstraint("CK_MapResourceInstance_Slot", "[Slot] BETWEEN 1 AND 2");
                    table.CheckConstraint("CK_MapResourceInstance_SpreadLimitNonNegative", "[SpreadLimit] IS NULL OR [SpreadLimit] >= 0");
                    table.ForeignKey(
                        name: "FK_MapResourceInstance_CampaignMap_CampaignMapId",
                        column: x => x.CampaignMapId,
                        principalSchema: "game",
                        principalTable: "CampaignMap",
                        principalColumn: "CampaignMapId");
                    table.ForeignKey(
                        name: "FK_MapResourceInstance_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MapResourceInstance_MapResourceDistributionScenario_ScenarioId",
                        column: x => x.MapResourceDistributionScenarioId,
                        principalSchema: "map",
                        principalTable: "MapResourceDistributionScenario",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MapResourceInstance_MapResourceType_MapResourceTypeId",
                        column: x => x.MapResourceTypeId,
                        principalSchema: "map",
                        principalTable: "MapResourceType",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "MovementHistory",
                schema: "units",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    UnitInstanceId = table.Column<int>(type: "int", nullable: false),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    UnitTemplateId = table.Column<int>(type: "int", nullable: false),
                    CommandId = table.Column<int>(type: "int", nullable: true),
                    EventType = table.Column<int>(type: "int", nullable: false),
                    FromCampaignMapTileId = table.Column<int>(type: "int", nullable: true),
                    CampaignMapTileId = table.Column<int>(type: "int", nullable: false),
                    PlayerTurnId = table.Column<int>(type: "int", nullable: false),
                    TurnSequence = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MovementHistory", x => x.Id);
                    table.CheckConstraint("CK_MovementHistory_FromTileOnlyWhenMoved", "([EventType] = 2 AND [FromCampaignMapTileId] IS NOT NULL) OR ([EventType] <> 2 AND [FromCampaignMapTileId] IS NULL)");
                    table.ForeignKey(
                        name: "FK_MovementHistory_CampaignMap_CampaignMapTileId",
                        column: x => x.CampaignMapTileId,
                        principalSchema: "game",
                        principalTable: "CampaignMap",
                        principalColumn: "CampaignMapId");
                    table.ForeignKey(
                        name: "FK_MovementHistory_CampaignMap_FromCampaignMapTileId",
                        column: x => x.FromCampaignMapTileId,
                        principalSchema: "game",
                        principalTable: "CampaignMap",
                        principalColumn: "CampaignMapId");
                    table.ForeignKey(
                        name: "FK_MovementHistory_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MovementHistory_PlayerTurn_PlayerTurnId",
                        column: x => x.PlayerTurnId,
                        principalSchema: "turns",
                        principalTable: "PlayerTurn",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MovementHistory_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MovementHistory_UnitTemplate_UnitTemplateId",
                        column: x => x.UnitTemplateId,
                        principalSchema: "unitdesigns",
                        principalTable: "UnitTemplate",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerCampaignMap",
                schema: "game",
                columns: table => new
                {
                    PlayerCampaignMapId = table.Column<int>(type: "int", nullable: false),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    CampaignMapId = table.Column<int>(type: "int", nullable: false),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    XCoord = table.Column<int>(type: "int", nullable: false),
                    YCoord = table.Column<int>(type: "int", nullable: false),
                    BiomeTypeId = table.Column<int>(type: "int", nullable: false),
                    CampaignMapGeographyTypeId = table.Column<int>(type: "int", nullable: false),
                    FirstSeenOnTurnId = table.Column<int>(type: "int", nullable: true),
                    LastSeenOnTurnId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerCampaignMap", x => x.PlayerCampaignMapId);
                    table.ForeignKey(
                        name: "FK_PlayerCampaignMap_CampaignBiomes_BiomeTypeId",
                        column: x => x.BiomeTypeId,
                        principalSchema: "map",
                        principalTable: "CampaignBiomes",
                        principalColumn: "BiomeTypeId");
                    table.ForeignKey(
                        name: "FK_PlayerCampaignMap_CampaignGeography_CampaignMapGeographyTypeId",
                        column: x => x.CampaignMapGeographyTypeId,
                        principalSchema: "map",
                        principalTable: "CampaignGeography",
                        principalColumn: "CampaignMapGeographyTypeId");
                    table.ForeignKey(
                        name: "FK_PlayerCampaignMap_CampaignMap_CampaignMapId",
                        column: x => x.CampaignMapId,
                        principalSchema: "game",
                        principalTable: "CampaignMap",
                        principalColumn: "CampaignMapId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PlayerCampaignMap_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerCampaignMap_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PlayerKnownForce",
                schema: "game",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    UnitInstanceId = table.Column<int>(type: "int", nullable: false),
                    OwnerPlayerId = table.Column<int>(type: "int", nullable: false),
                    UnitTemplateId = table.Column<int>(type: "int", nullable: false),
                    HealthyTroops = table.Column<int>(type: "int", nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Fidelity = table.Column<int>(type: "int", nullable: false),
                    LastSeenCampaignMapTileId = table.Column<int>(type: "int", nullable: false),
                    LastSeenPlayerTurnId = table.Column<int>(type: "int", nullable: false),
                    LastSeenTurnSequence = table.Column<int>(type: "int", nullable: false),
                    ExitDirection = table.Column<int>(type: "int", nullable: true),
                    StillVisible = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerKnownForce", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlayerKnownForce_CampaignMap_LastSeenCampaignMapTileId",
                        column: x => x.LastSeenCampaignMapTileId,
                        principalSchema: "game",
                        principalTable: "CampaignMap",
                        principalColumn: "CampaignMapId");
                    table.ForeignKey(
                        name: "FK_PlayerKnownForce_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerKnownForce_PlayerTurn_LastSeenPlayerTurnId",
                        column: x => x.LastSeenPlayerTurnId,
                        principalSchema: "turns",
                        principalTable: "PlayerTurn",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerKnownForce_Player_OwnerPlayerId",
                        column: x => x.OwnerPlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerKnownForce_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerKnownForce_UnitTemplate_UnitTemplateId",
                        column: x => x.UnitTemplateId,
                        principalSchema: "unitdesigns",
                        principalTable: "UnitTemplate",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerKnownTileAsset",
                schema: "game",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    CampaignMapId = table.Column<int>(type: "int", nullable: false),
                    AssetId = table.Column<int>(type: "int", nullable: false),
                    Quantity = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerKnownTileAsset", x => x.Id);
                    table.CheckConstraint("CK_PlayerKnownTileAsset_QuantityWholePositive", "[Quantity] > 0 AND [Quantity] % 1000 = 0");
                    table.ForeignKey(
                        name: "FK_PlayerKnownTileAsset_Asset_AssetId",
                        column: x => x.AssetId,
                        principalSchema: "assets",
                        principalTable: "Asset",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerKnownTileAsset_CampaignMap_CampaignMapId",
                        column: x => x.CampaignMapId,
                        principalSchema: "game",
                        principalTable: "CampaignMap",
                        principalColumn: "CampaignMapId");
                    table.ForeignKey(
                        name: "FK_PlayerKnownTileAsset_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerKnownTileAsset_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerNotification",
                schema: "game",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    RoundNumber = table.Column<int>(type: "int", nullable: false),
                    NotificationType = table.Column<int>(type: "int", nullable: false),
                    SubjectType = table.Column<int>(type: "int", nullable: true),
                    SubjectId = table.Column<int>(type: "int", nullable: true),
                    CampaignMapTileId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerNotification", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlayerNotification_CampaignMap_CampaignMapTileId",
                        column: x => x.CampaignMapTileId,
                        principalSchema: "game",
                        principalTable: "CampaignMap",
                        principalColumn: "CampaignMapId");
                    table.ForeignKey(
                        name: "FK_PlayerNotification_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerNotification_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerSeenMapResource",
                schema: "game",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    CampaignMapId = table.Column<int>(type: "int", nullable: false),
                    Slot = table.Column<byte>(type: "tinyint", nullable: false),
                    MapResourceTypeId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerSeenMapResource", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlayerSeenMapResource_CampaignMap_CampaignMapId",
                        column: x => x.CampaignMapId,
                        principalSchema: "game",
                        principalTable: "CampaignMap",
                        principalColumn: "CampaignMapId");
                    table.ForeignKey(
                        name: "FK_PlayerSeenMapResource_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerSeenMapResource_MapResourceType_MapResourceTypeId",
                        column: x => x.MapResourceTypeId,
                        principalSchema: "map",
                        principalTable: "MapResourceType",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerSeenMapResource_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "StructureInstances",
                schema: "game",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    CampaignMapTileId = table.Column<int>(type: "int", nullable: false),
                    BattleMapTileId = table.Column<int>(type: "int", nullable: true),
                    StructureId = table.Column<int>(type: "int", nullable: false),
                    SlotType = table.Column<int>(type: "int", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    OwnedByPlayerId = table.Column<int>(type: "int", nullable: false),
                    CreatedOnTurnId = table.Column<int>(type: "int", nullable: false),
                    BuildPointsProgress = table.Column<long>(type: "bigint", nullable: false),
                    BuildPointsPerTurn = table.Column<long>(type: "bigint", nullable: false),
                    CompletedOnTurnId = table.Column<int>(type: "int", nullable: true),
                    RemovedOnTurnId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StructureInstances", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StructureInstances_CampaignMap_CampaignMapTileId",
                        column: x => x.CampaignMapTileId,
                        principalSchema: "game",
                        principalTable: "CampaignMap",
                        principalColumn: "CampaignMapId");
                    table.ForeignKey(
                        name: "FK_StructureInstances_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_StructureInstances_Player_OwnedByPlayerId",
                        column: x => x.OwnedByPlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_StructureInstances_Structures_StructureId",
                        column: x => x.StructureId,
                        principalSchema: "structure",
                        principalTable: "Structures",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TileAsset",
                schema: "game",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    CampaignMapId = table.Column<int>(type: "int", nullable: false),
                    AssetId = table.Column<int>(type: "int", nullable: false),
                    Quantity = table.Column<long>(type: "bigint", nullable: false),
                    DroppedOnRound = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TileAsset", x => x.Id);
                    table.CheckConstraint("CK_TileAsset_QuantityWholePositive", "[Quantity] > 0 AND [Quantity] % 1000 = 0");
                    table.ForeignKey(
                        name: "FK_TileAsset_Asset_AssetId",
                        column: x => x.AssetId,
                        principalSchema: "assets",
                        principalTable: "Asset",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TileAsset_CampaignMap_CampaignMapId",
                        column: x => x.CampaignMapId,
                        principalSchema: "game",
                        principalTable: "CampaignMap",
                        principalColumn: "CampaignMapId");
                    table.ForeignKey(
                        name: "FK_TileAsset_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "MapResourceInstanceAmount",
                schema: "game",
                columns: table => new
                {
                    MapResourceInstanceId = table.Column<int>(type: "int", nullable: false),
                    AssetId = table.Column<int>(type: "int", nullable: false),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MapResourceInstanceAmount", x => new { x.MapResourceInstanceId, x.AssetId });
                    table.CheckConstraint("CK_MapResourceInstanceAmount_AmountNonNegative", "[Amount] >= 0");
                    table.ForeignKey(
                        name: "FK_MapResourceInstanceAmount_Asset_AssetId",
                        column: x => x.AssetId,
                        principalSchema: "assets",
                        principalTable: "Asset",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MapResourceInstanceAmount_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MapResourceInstanceAmount_MapResourceInstance_MapResourceInstanceId",
                        column: x => x.MapResourceInstanceId,
                        principalSchema: "game",
                        principalTable: "MapResourceInstance",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "MapResourceInstanceLayer",
                schema: "game",
                columns: table => new
                {
                    MapResourceInstanceId = table.Column<int>(type: "int", nullable: false),
                    LayerNumber = table.Column<int>(type: "int", nullable: false),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    AssetId = table.Column<int>(type: "int", nullable: true),
                    Quantity = table.Column<long>(type: "bigint", nullable: false),
                    EstimationFuzzyFactor = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MapResourceInstanceLayer", x => new { x.MapResourceInstanceId, x.LayerNumber });
                    table.CheckConstraint("CK_MapResourceInstanceLayer_LayerNumberPositive", "[LayerNumber] >= 1");
                    table.CheckConstraint("CK_MapResourceInstanceLayer_Quantity", "[Quantity] >= 0 AND ([AssetId] IS NOT NULL OR [Quantity] = 0)");
                    table.ForeignKey(
                        name: "FK_MapResourceInstanceLayer_Asset_AssetId",
                        column: x => x.AssetId,
                        principalSchema: "assets",
                        principalTable: "Asset",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MapResourceInstanceLayer_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MapResourceInstanceLayer_MapResourceInstance_MapResourceInstanceId",
                        column: x => x.MapResourceInstanceId,
                        principalSchema: "game",
                        principalTable: "MapResourceInstance",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerKnownMapResource",
                schema: "game",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    MapResourceInstanceId = table.Column<int>(type: "int", nullable: false),
                    DiscoveredOnRound = table.Column<int>(type: "int", nullable: false),
                    DeepestLayerSurveyed = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerKnownMapResource", x => x.Id);
                    table.CheckConstraint("CK_PlayerKnownMapResource_DeepestLayerSurveyedPositive", "[DeepestLayerSurveyed] IS NULL OR [DeepestLayerSurveyed] >= 1");
                    table.ForeignKey(
                        name: "FK_PlayerKnownMapResource_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerKnownMapResource_MapResourceInstance_MapResourceInstanceId",
                        column: x => x.MapResourceInstanceId,
                        principalSchema: "game",
                        principalTable: "MapResourceInstance",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerKnownMapResource_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerKnownStructure",
                schema: "game",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    StructureInstanceId = table.Column<int>(type: "int", nullable: false),
                    StructureId = table.Column<int>(type: "int", nullable: false),
                    OwnerPlayerId = table.Column<int>(type: "int", nullable: false),
                    ObservedCompletionPercent = table.Column<double>(type: "float", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Fidelity = table.Column<int>(type: "int", nullable: false),
                    CampaignMapTileId = table.Column<int>(type: "int", nullable: false),
                    LastSeenPlayerTurnId = table.Column<int>(type: "int", nullable: false),
                    LastSeenTurnSequence = table.Column<int>(type: "int", nullable: false),
                    StillVisible = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerKnownStructure", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlayerKnownStructure_CampaignMap_CampaignMapTileId",
                        column: x => x.CampaignMapTileId,
                        principalSchema: "game",
                        principalTable: "CampaignMap",
                        principalColumn: "CampaignMapId");
                    table.ForeignKey(
                        name: "FK_PlayerKnownStructure_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerKnownStructure_PlayerTurn_LastSeenPlayerTurnId",
                        column: x => x.LastSeenPlayerTurnId,
                        principalSchema: "turns",
                        principalTable: "PlayerTurn",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerKnownStructure_Player_OwnerPlayerId",
                        column: x => x.OwnerPlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerKnownStructure_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerKnownStructure_StructureInstances_StructureInstanceId",
                        column: x => x.StructureInstanceId,
                        principalSchema: "game",
                        principalTable: "StructureInstances",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerKnownStructure_Structures_StructureId",
                        column: x => x.StructureId,
                        principalSchema: "structure",
                        principalTable: "Structures",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerReport",
                schema: "game",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    RecipientPlayerId = table.Column<int>(type: "int", nullable: false),
                    RaisedDuringPlayerTurnId = table.Column<int>(type: "int", nullable: false),
                    ReportType = table.Column<int>(type: "int", nullable: false),
                    SubjectUnitInstanceId = table.Column<int>(type: "int", nullable: true),
                    SubjectOwnerPlayerId = table.Column<int>(type: "int", nullable: true),
                    SubjectUnitTemplateId = table.Column<int>(type: "int", nullable: true),
                    SubjectHealthyTroops = table.Column<int>(type: "int", nullable: true),
                    Fidelity = table.Column<int>(type: "int", nullable: false),
                    FirstCampaignMapTileId = table.Column<int>(type: "int", nullable: false),
                    LastCampaignMapTileId = table.Column<int>(type: "int", nullable: false),
                    FirstTurnSequence = table.Column<int>(type: "int", nullable: false),
                    LastTurnSequence = table.Column<int>(type: "int", nullable: false),
                    ExitDirection = table.Column<int>(type: "int", nullable: true),
                    StillVisible = table.Column<bool>(type: "bit", nullable: false),
                    AppearedInView = table.Column<bool>(type: "bit", nullable: false),
                    DestroyedInView = table.Column<bool>(type: "bit", nullable: false),
                    SubjectStructureInstanceId = table.Column<int>(type: "int", nullable: true),
                    SubjectStructureId = table.Column<int>(type: "int", nullable: true),
                    SubjectCompletionPercent = table.Column<double>(type: "float", nullable: true),
                    SubjectPreviousOwnerPlayerId = table.Column<int>(type: "int", nullable: true),
                    CompletedInView = table.Column<bool>(type: "bit", nullable: true),
                    CapturedInView = table.Column<bool>(type: "bit", nullable: true),
                    SubjectBattleId = table.Column<int>(type: "int", nullable: true),
                    SubjectGroundHeldByPlayerId = table.Column<int>(type: "int", nullable: true),
                    SubjectTroopsLost = table.Column<int>(type: "int", nullable: true),
                    SideJoinedInView = table.Column<bool>(type: "bit", nullable: true),
                    SideLeftInView = table.Column<bool>(type: "bit", nullable: true),
                    TrackOrdinal = table.Column<int>(type: "int", nullable: false),
                    FirstWitnessId = table.Column<int>(type: "int", nullable: false),
                    FirstWitnessRecordType = table.Column<int>(type: "int", nullable: false),
                    FirstWitnessOwnerPlayerId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerReport", x => x.Id);
                    table.CheckConstraint("CK_PlayerReport_OneSubject", "(CASE WHEN [SubjectUnitInstanceId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [SubjectStructureInstanceId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [SubjectBattleId] IS NULL THEN 0 ELSE 1 END) <= 1");
                    table.ForeignKey(
                        name: "FK_PlayerReport_Battle_SubjectBattleId",
                        column: x => x.SubjectBattleId,
                        principalSchema: "battle",
                        principalTable: "Battle",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerReport_CampaignMap_FirstCampaignMapTileId",
                        column: x => x.FirstCampaignMapTileId,
                        principalSchema: "game",
                        principalTable: "CampaignMap",
                        principalColumn: "CampaignMapId");
                    table.ForeignKey(
                        name: "FK_PlayerReport_CampaignMap_LastCampaignMapTileId",
                        column: x => x.LastCampaignMapTileId,
                        principalSchema: "game",
                        principalTable: "CampaignMap",
                        principalColumn: "CampaignMapId");
                    table.ForeignKey(
                        name: "FK_PlayerReport_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerReport_PlayerTurn_RaisedDuringPlayerTurnId",
                        column: x => x.RaisedDuringPlayerTurnId,
                        principalSchema: "turns",
                        principalTable: "PlayerTurn",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerReport_Player_FirstWitnessOwnerPlayerId",
                        column: x => x.FirstWitnessOwnerPlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerReport_Player_RecipientPlayerId",
                        column: x => x.RecipientPlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerReport_Player_SubjectGroundHeldByPlayerId",
                        column: x => x.SubjectGroundHeldByPlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerReport_Player_SubjectOwnerPlayerId",
                        column: x => x.SubjectOwnerPlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerReport_Player_SubjectPreviousOwnerPlayerId",
                        column: x => x.SubjectPreviousOwnerPlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerReport_StructureInstances_SubjectStructureInstanceId",
                        column: x => x.SubjectStructureInstanceId,
                        principalSchema: "game",
                        principalTable: "StructureInstances",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerReport_Structures_SubjectStructureId",
                        column: x => x.SubjectStructureId,
                        principalSchema: "structure",
                        principalTable: "Structures",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerReport_UnitTemplate_SubjectUnitTemplateId",
                        column: x => x.SubjectUnitTemplateId,
                        principalSchema: "unitdesigns",
                        principalTable: "UnitTemplate",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Settlements",
                schema: "settlement",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    StructureInstanceId = table.Column<int>(type: "int", nullable: false),
                    FoundingPlayerId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Tier = table.Column<int>(type: "int", nullable: false),
                    FoundedOnRoundNumber = table.Column<int>(type: "int", nullable: false),
                    FoundedOnTurnId = table.Column<int>(type: "int", nullable: false),
                    ParentSettlementId = table.Column<int>(type: "int", nullable: true),
                    SpareWorkers = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Settlements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Settlements_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Settlements_Player_FoundingPlayerId",
                        column: x => x.FoundingPlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Settlements_Settlements_ParentSettlementId",
                        column: x => x.ParentSettlementId,
                        principalSchema: "settlement",
                        principalTable: "Settlements",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Settlements_StructureInstances_StructureInstanceId",
                        column: x => x.StructureInstanceId,
                        principalSchema: "game",
                        principalTable: "StructureInstances",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "StructureHistory",
                schema: "structure",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    StructureInstanceId = table.Column<int>(type: "int", nullable: false),
                    StructureId = table.Column<int>(type: "int", nullable: false),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    PreviousOwnerPlayerId = table.Column<int>(type: "int", nullable: true),
                    EventType = table.Column<int>(type: "int", nullable: false),
                    CompletionPercent = table.Column<double>(type: "float", nullable: false),
                    CampaignMapTileId = table.Column<int>(type: "int", nullable: false),
                    PlayerTurnId = table.Column<int>(type: "int", nullable: false),
                    TurnSequence = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StructureHistory", x => x.Id);
                    table.CheckConstraint("CK_StructureHistory_PreviousOwnerOnlyWhenCaptured", "([EventType] = 4 AND [PreviousOwnerPlayerId] IS NOT NULL) OR ([EventType] <> 4 AND [PreviousOwnerPlayerId] IS NULL)");
                    table.ForeignKey(
                        name: "FK_StructureHistory_CampaignMap_CampaignMapTileId",
                        column: x => x.CampaignMapTileId,
                        principalSchema: "game",
                        principalTable: "CampaignMap",
                        principalColumn: "CampaignMapId");
                    table.ForeignKey(
                        name: "FK_StructureHistory_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_StructureHistory_PlayerTurn_PlayerTurnId",
                        column: x => x.PlayerTurnId,
                        principalSchema: "turns",
                        principalTable: "PlayerTurn",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_StructureHistory_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_StructureHistory_Player_PreviousOwnerPlayerId",
                        column: x => x.PreviousOwnerPlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_StructureHistory_StructureInstances_StructureInstanceId",
                        column: x => x.StructureInstanceId,
                        principalSchema: "game",
                        principalTable: "StructureInstances",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_StructureHistory_Structures_StructureId",
                        column: x => x.StructureId,
                        principalSchema: "structure",
                        principalTable: "Structures",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerReportPathTile",
                schema: "game",
                columns: table => new
                {
                    PlayerReportId = table.Column<long>(type: "bigint", nullable: false),
                    Ordinal = table.Column<int>(type: "int", nullable: false),
                    CampaignMapTileId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerReportPathTile", x => new { x.PlayerReportId, x.Ordinal });
                    table.ForeignKey(
                        name: "FK_PlayerReportPathTile_CampaignMap_CampaignMapTileId",
                        column: x => x.CampaignMapTileId,
                        principalSchema: "game",
                        principalTable: "CampaignMap",
                        principalColumn: "CampaignMapId");
                    table.ForeignKey(
                        name: "FK_PlayerReportPathTile_PlayerReport_PlayerReportId",
                        column: x => x.PlayerReportId,
                        principalSchema: "game",
                        principalTable: "PlayerReport",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerAssetProduction",
                schema: "assets",
                columns: table => new
                {
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    RoundNumber = table.Column<int>(type: "int", nullable: false),
                    AssetId = table.Column<int>(type: "int", nullable: false),
                    SettlementId = table.Column<int>(type: "int", nullable: false),
                    ProducedQuantity = table.Column<long>(type: "bigint", nullable: false),
                    LostQuantity = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerAssetProduction", x => new { x.PlayerId, x.RoundNumber, x.AssetId, x.SettlementId });
                    table.ForeignKey(
                        name: "FK_PlayerAssetProduction_Asset_AssetId",
                        column: x => x.AssetId,
                        principalSchema: "assets",
                        principalTable: "Asset",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerAssetProduction_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerAssetProduction_Settlements_SettlementId",
                        column: x => x.SettlementId,
                        principalSchema: "settlement",
                        principalTable: "Settlements",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlayerMilestone",
                schema: "game",
                columns: table => new
                {
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    MilestoneType = table.Column<int>(type: "int", nullable: false),
                    ReachedOnRound = table.Column<int>(type: "int", nullable: false),
                    SettlementId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerMilestone", x => new { x.PlayerId, x.MilestoneType });
                    table.ForeignKey(
                        name: "FK_PlayerMilestone_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlayerMilestone_Settlements_SettlementId",
                        column: x => x.SettlementId,
                        principalSchema: "settlement",
                        principalTable: "Settlements",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "SettlementBuilding",
                schema: "settlement",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SettlementId = table.Column<int>(type: "int", nullable: false),
                    BuildingId = table.Column<int>(type: "int", nullable: false),
                    BuildPointsProgress = table.Column<long>(type: "bigint", nullable: false),
                    HitPoints = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SettlementBuilding", x => x.Id);
                    table.CheckConstraint("CK_SettlementBuilding_BuildPointsProgress", "[BuildPointsProgress] >= 0");
                    table.CheckConstraint("CK_SettlementBuilding_HitPoints", "[HitPoints] >= 0");
                    table.ForeignKey(
                        name: "FK_SettlementBuilding_Building_BuildingId",
                        column: x => x.BuildingId,
                        principalSchema: "settlement",
                        principalTable: "Building",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_SettlementBuilding_Settlements_SettlementId",
                        column: x => x.SettlementId,
                        principalSchema: "settlement",
                        principalTable: "Settlements",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "SettlementExpansionTiles",
                schema: "settlement",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SettlementId = table.Column<int>(type: "int", nullable: false),
                    CampaignMapId = table.Column<int>(type: "int", nullable: false),
                    ExpansionOrder = table.Column<int>(type: "int", nullable: true),
                    Selection = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SettlementExpansionTiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SettlementExpansionTiles_CampaignMap_CampaignMapId",
                        column: x => x.CampaignMapId,
                        principalSchema: "game",
                        principalTable: "CampaignMap",
                        principalColumn: "CampaignMapId");
                    table.ForeignKey(
                        name: "FK_SettlementExpansionTiles_Settlements_SettlementId",
                        column: x => x.SettlementId,
                        principalSchema: "settlement",
                        principalTable: "Settlements",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "SettlementPopulationChange",
                schema: "settlement",
                columns: table => new
                {
                    SettlementId = table.Column<int>(type: "int", nullable: false),
                    RoundNumber = table.Column<int>(type: "int", nullable: false),
                    Births = table.Column<int>(type: "int", nullable: false),
                    Arrivals = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SettlementPopulationChange", x => new { x.SettlementId, x.RoundNumber });
                    table.ForeignKey(
                        name: "FK_SettlementPopulationChange_Settlements_SettlementId",
                        column: x => x.SettlementId,
                        principalSchema: "settlement",
                        principalTable: "Settlements",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "UnitInstances",
                schema: "units",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    CampaignMapTileId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    BattleId = table.Column<int>(type: "int", nullable: true),
                    DeploymentArea = table.Column<int>(type: "int", nullable: true),
                    UnitTemplateId = table.Column<int>(type: "int", nullable: false),
                    InitialStrength = table.Column<int>(type: "int", nullable: false),
                    InjuredCount = table.Column<int>(type: "int", nullable: false),
                    HealthyCount = table.Column<int>(type: "int", nullable: false),
                    StarvedOnRound = table.Column<int>(type: "int", nullable: true),
                    PopulationAssetId = table.Column<int>(type: "int", nullable: false),
                    NationalityPlayerId = table.Column<int>(type: "int", nullable: false),
                    ControlledSinceRound = table.Column<int>(type: "int", nullable: true),
                    CampaignMovementRemaining = table.Column<long>(type: "bigint", nullable: false),
                    CampaignMovementReplenishedOnRound = table.Column<int>(type: "int", nullable: false),
                    CampaignMovementAtTurnStart = table.Column<long>(type: "bigint", nullable: false),
                    CommandId = table.Column<int>(type: "int", nullable: true),
                    BuildingStructureInstanceId = table.Column<int>(type: "int", nullable: true),
                    HomeSettlementId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnitInstances", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UnitInstances_Asset_PopulationAssetId",
                        column: x => x.PopulationAssetId,
                        principalSchema: "assets",
                        principalTable: "Asset",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UnitInstances_Battle_BattleId",
                        column: x => x.BattleId,
                        principalSchema: "battle",
                        principalTable: "Battle",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UnitInstances_CampaignMap_CampaignMapTileId",
                        column: x => x.CampaignMapTileId,
                        principalSchema: "game",
                        principalTable: "CampaignMap",
                        principalColumn: "CampaignMapId");
                    table.ForeignKey(
                        name: "FK_UnitInstances_Commands_CommandId",
                        column: x => x.CommandId,
                        principalSchema: "units",
                        principalTable: "Commands",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UnitInstances_GameIndex_GameId",
                        column: x => x.GameId,
                        principalSchema: "game",
                        principalTable: "GameIndex",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UnitInstances_Player_NationalityPlayerId",
                        column: x => x.NationalityPlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UnitInstances_Player_PlayerId",
                        column: x => x.PlayerId,
                        principalSchema: "game",
                        principalTable: "Player",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UnitInstances_Settlements_HomeSettlementId",
                        column: x => x.HomeSettlementId,
                        principalSchema: "settlement",
                        principalTable: "Settlements",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UnitInstances_StructureInstances_BuildingStructureInstanceId",
                        column: x => x.BuildingStructureInstanceId,
                        principalSchema: "game",
                        principalTable: "StructureInstances",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UnitInstances_UnitTemplate_UnitTemplateId",
                        column: x => x.UnitTemplateId,
                        principalSchema: "unitdesigns",
                        principalTable: "UnitTemplate",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ForceOrders",
                schema: "units",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    UnitInstanceId = table.Column<int>(type: "int", nullable: true),
                    CommandId = table.Column<int>(type: "int", nullable: true),
                    OrderType = table.Column<int>(type: "int", nullable: false),
                    OrderStatus = table.Column<int>(type: "int", nullable: false),
                    TargetCampaignMapTileId = table.Column<int>(type: "int", nullable: true),
                    StructureInstanceId = table.Column<int>(type: "int", nullable: true),
                    ResourceDefinitionId = table.Column<int>(type: "int", nullable: true),
                    CurrentMovementStepIndex = table.Column<int>(type: "int", nullable: true),
                    WorkRequired = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: true),
                    WorkCompleted = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false, defaultValue: 0m),
                    EffectiveFromTurnNumber = table.Column<int>(type: "int", nullable: true),
                    TradeSourceStructureInstanceId = table.Column<int>(type: "int", nullable: true),
                    TradeTargetStructureInstanceId = table.Column<int>(type: "int", nullable: true),
                    DefendTargetUnitInstanceId = table.Column<int>(type: "int", nullable: true),
                    DefendTargetStructureInstanceId = table.Column<int>(type: "int", nullable: true),
                    CreatedTurnNumber = table.Column<int>(type: "int", nullable: false),
                    LastProcessedTurnNumber = table.Column<int>(type: "int", nullable: true),
                    CompletedTurnNumber = table.Column<int>(type: "int", nullable: true),
                    FailureReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CancellationReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ForceOrders", x => x.Id);
                    table.CheckConstraint("CK_ForceOrders_UnitOrCommandXor", "([UnitInstanceId] IS NOT NULL AND [CommandId] IS NULL) OR ([UnitInstanceId] IS NULL AND [CommandId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_ForceOrders_Commands_CommandId",
                        column: x => x.CommandId,
                        principalSchema: "units",
                        principalTable: "Commands",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ForceOrders_UnitInstances_UnitInstanceId",
                        column: x => x.UnitInstanceId,
                        principalSchema: "units",
                        principalTable: "UnitInstances",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ForceOrderMovementSteps",
                schema: "units",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ForceOrderId = table.Column<int>(type: "int", nullable: false),
                    StepIndex = table.Column<int>(type: "int", nullable: false),
                    CampaignMapTileId = table.Column<int>(type: "int", nullable: false),
                    MovementCost = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    IsCompleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    CompletedTurnNumber = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ForceOrderMovementSteps", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ForceOrderMovementSteps_ForceOrders_ForceOrderId",
                        column: x => x.ForceOrderId,
                        principalSchema: "units",
                        principalTable: "ForceOrders",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ForceOrderParticipants",
                schema: "units",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ForceOrderId = table.Column<int>(type: "int", nullable: false),
                    UnitInstanceId = table.Column<int>(type: "int", nullable: false),
                    Role = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ForceOrderParticipants", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ForceOrderParticipants_ForceOrders_ForceOrderId",
                        column: x => x.ForceOrderId,
                        principalSchema: "units",
                        principalTable: "ForceOrders",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ForceOrderParticipants_UnitInstances_UnitInstanceId",
                        column: x => x.UnitInstanceId,
                        principalSchema: "units",
                        principalTable: "UnitInstances",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Asset_AssetCategoryId",
                schema: "assets",
                table: "Asset",
                column: "AssetCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Asset_AssetGroupId",
                schema: "assets",
                table: "Asset",
                column: "AssetGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_Asset_AssetMetaCategoryId",
                schema: "assets",
                table: "Asset",
                column: "AssetMetaCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Asset_Code",
                schema: "assets",
                table: "Asset",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Asset_DisplayName",
                schema: "assets",
                table: "Asset",
                column: "DisplayName");

            migrationBuilder.CreateIndex(
                name: "IX_Asset_StorageClassId",
                schema: "assets",
                table: "Asset",
                column: "StorageClassId");

            migrationBuilder.CreateIndex(
                name: "IX_AssetBank_Player_Kind_NetworkKey",
                schema: "assets",
                table: "AssetBank",
                columns: new[] { "PlayerId", "Kind", "NetworkKey" });

            migrationBuilder.CreateIndex(
                name: "UX_AssetBank_Settlement",
                schema: "assets",
                table: "AssetBank",
                column: "SettlementId",
                unique: true,
                filter: "[SettlementId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_AssetBank_UnitInstance",
                schema: "assets",
                table: "AssetBank",
                column: "UnitInstanceId",
                unique: true,
                filter: "[UnitInstanceId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AssetBankBalance_AssetId",
                schema: "assets",
                table: "AssetBankBalance",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_AssetCategory_AssetMetaCategoryId_DisplayName",
                schema: "assets",
                table: "AssetCategory",
                columns: new[] { "AssetMetaCategoryId", "DisplayName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssetCategory_Code",
                schema: "assets",
                table: "AssetCategory",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssetGroup_AssetCategoryId_DisplayName",
                schema: "assets",
                table: "AssetGroup",
                columns: new[] { "AssetCategoryId", "DisplayName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssetGroup_AssetCategoryId_SortOrder",
                schema: "assets",
                table: "AssetGroup",
                columns: new[] { "AssetCategoryId", "SortOrder" },
                unique: true,
                filter: "[SortOrder] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AssetGroup_Code",
                schema: "assets",
                table: "AssetGroup",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssetMetaCategory_Code",
                schema: "assets",
                table: "AssetMetaCategory",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssetMetaCategory_DisplayName",
                schema: "assets",
                table: "AssetMetaCategory",
                column: "DisplayName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Processing_ProcessType",
                schema: "system",
                table: "BackgroundProcessing",
                column: "ProcessType");

            migrationBuilder.CreateIndex(
                name: "IX_Processing_Status",
                schema: "system",
                table: "BackgroundProcessing",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_Battle_GameId",
                schema: "battle",
                table: "Battle",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_Battle_OriginalTileOwnerId",
                schema: "battle",
                table: "Battle",
                column: "OriginalTileOwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Battle_VictorId",
                schema: "battle",
                table: "Battle",
                column: "VictorId");

            migrationBuilder.CreateIndex(
                name: "UX_Battle_Game_Tile_Open",
                schema: "battle",
                table: "Battle",
                columns: new[] { "GameId", "CampaignMapTileId" },
                unique: true,
                filter: "[ConcludedAtRoundNumber] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BattleHistory_Battle_Turn_Sequence",
                schema: "battle",
                table: "BattleHistory",
                columns: new[] { "BattleId", "PlayerTurnId", "TurnSequence" });

            migrationBuilder.CreateIndex(
                name: "IX_BattleHistory_CampaignMapTileId",
                schema: "battle",
                table: "BattleHistory",
                column: "CampaignMapTileId");

            migrationBuilder.CreateIndex(
                name: "IX_BattleHistory_GameId",
                schema: "battle",
                table: "BattleHistory",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_BattleHistory_GroundHeldByPlayerId",
                schema: "battle",
                table: "BattleHistory",
                column: "GroundHeldByPlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_BattleHistory_ParticipantPlayerId",
                schema: "battle",
                table: "BattleHistory",
                column: "ParticipantPlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_BattleHistory_Turn_Sequence",
                schema: "battle",
                table: "BattleHistory",
                columns: new[] { "PlayerTurnId", "TurnSequence" });

            migrationBuilder.CreateIndex(
                name: "IX_BattleMap_BattleMapBiomeTypeId",
                schema: "battle",
                table: "BattleMap",
                column: "BattleMapBiomeTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_BattleMap_BattleMapIndexId",
                schema: "battle",
                table: "BattleMap",
                column: "BattleMapIndexId");

            migrationBuilder.CreateIndex(
                name: "IX_BattleMap_BattleMapIndexId_XCoord_YCoord",
                schema: "battle",
                table: "BattleMap",
                columns: new[] { "BattleMapIndexId", "XCoord", "YCoord" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BattleMap_BiomeTypeId",
                schema: "battle",
                table: "BattleMap",
                column: "BiomeTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_BattleMapIndex_CampaignMapId",
                schema: "battle",
                table: "BattleMapIndex",
                column: "CampaignMapId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BattleMovementHistory_Battle_Turn_Sequence",
                schema: "battle",
                table: "BattleMovementHistory",
                columns: new[] { "BattleId", "PlayerTurnId", "TurnSequence" });

            migrationBuilder.CreateIndex(
                name: "IX_BattleMovementHistory_FromBattleMapTileId",
                schema: "battle",
                table: "BattleMovementHistory",
                column: "FromBattleMapTileId");

            migrationBuilder.CreateIndex(
                name: "IX_BattleMovementHistory_GameId",
                schema: "battle",
                table: "BattleMovementHistory",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_BattleMovementHistory_PlayerId",
                schema: "battle",
                table: "BattleMovementHistory",
                column: "PlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_BattleMovementHistory_PlayerTurnId",
                schema: "battle",
                table: "BattleMovementHistory",
                column: "PlayerTurnId");

            migrationBuilder.CreateIndex(
                name: "IX_BattleMovementHistory_ToBattleMapTileId",
                schema: "battle",
                table: "BattleMovementHistory",
                column: "ToBattleMapTileId");

            migrationBuilder.CreateIndex(
                name: "IX_BattleMovementHistory_UnitTemplateId",
                schema: "battle",
                table: "BattleMovementHistory",
                column: "UnitTemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_BattleMovementWitness_GameId",
                schema: "battle",
                table: "BattleMovementWitness",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_BattleMovementWitness_PlayerId",
                schema: "battle",
                table: "BattleMovementWitness",
                column: "PlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_BattleParticipant_BattleId_IsStillInBattle",
                schema: "battle",
                table: "BattleParticipant",
                columns: new[] { "BattleId", "IsStillInBattle" });

            migrationBuilder.CreateIndex(
                name: "IX_BattleParticipant_PlayerId_IsStillInBattle",
                schema: "battle",
                table: "BattleParticipant",
                columns: new[] { "PlayerId", "IsStillInBattle" });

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

            migrationBuilder.CreateIndex(
                name: "IX_Building_UpgradesFromBuildingId",
                schema: "settlement",
                table: "Building",
                column: "UpgradesFromBuildingId");

            migrationBuilder.CreateIndex(
                name: "UX_Building_Code",
                schema: "settlement",
                table: "Building",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BuildingStorageGrant_StorageClassId",
                schema: "settlement",
                table: "BuildingStorageGrant",
                column: "StorageClassId");

            migrationBuilder.CreateIndex(
                name: "UX_BuildingStorageGrant_Building_StorageClass",
                schema: "settlement",
                table: "BuildingStorageGrant",
                columns: new[] { "BuildingId", "StorageClassId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CampaignMap_BiomeTypeId",
                schema: "game",
                table: "CampaignMap",
                column: "BiomeTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignMap_CampaignMapGeographyTypeId",
                schema: "game",
                table: "CampaignMap",
                column: "CampaignMapGeographyTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignMap_FirstSeenByPlayerId",
                schema: "game",
                table: "CampaignMap",
                column: "FirstSeenByPlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignMap_Game_OwnedByPlayer",
                schema: "game",
                table: "CampaignMap",
                columns: new[] { "GameId", "OwnedByPlayerId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignMap_LastOwnedByPlayerId",
                schema: "game",
                table: "CampaignMap",
                column: "LastOwnedByPlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignMap_LastVisitedByPlayerId",
                schema: "game",
                table: "CampaignMap",
                column: "LastVisitedByPlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignMap_OccupiedByPlayerId",
                schema: "game",
                table: "CampaignMap",
                column: "OccupiedByPlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignMap_OwnedByPlayerId",
                schema: "game",
                table: "CampaignMap",
                column: "OwnedByPlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignMap_OwnedBySettlementId",
                schema: "game",
                table: "CampaignMap",
                column: "OwnedBySettlementId");

            migrationBuilder.CreateIndex(
                name: "UX_CampaignMap_Game_X_Y",
                schema: "game",
                table: "CampaignMap",
                columns: new[] { "GameId", "XCoord", "YCoord" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CampaignMapClaim_Game_Player",
                schema: "game",
                table: "CampaignMapClaim",
                columns: new[] { "GameId", "PlayerId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignMapClaim_PlayerId",
                schema: "game",
                table: "CampaignMapClaim",
                column: "PlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignMapDepletion_GameId",
                schema: "game",
                table: "CampaignMapDepletion",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignMapGallery_BiomeTypeId",
                schema: "mapgallery",
                table: "CampaignMapGallery",
                column: "BiomeTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignMapGallery_CampaignMapGalleryIndexId",
                schema: "mapgallery",
                table: "CampaignMapGallery",
                column: "CampaignMapGalleryIndexId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignMapGallery_CampaignMapGeographyTypeId",
                schema: "mapgallery",
                table: "CampaignMapGallery",
                column: "CampaignMapGeographyTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignMapGalleryResource_MapResourceDistributionScenarioId",
                schema: "mapgallery",
                table: "CampaignMapGalleryResource",
                column: "MapResourceDistributionScenarioId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignMapGalleryResource_MapResourceTypeId",
                schema: "mapgallery",
                table: "CampaignMapGalleryResource",
                column: "MapResourceTypeId");

            migrationBuilder.CreateIndex(
                name: "UX_CampaignMapGalleryResource_Tile_Slot",
                schema: "mapgallery",
                table: "CampaignMapGalleryResource",
                columns: new[] { "CampaignMapGalleryId", "Slot" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_CampaignMapGalleryResource_Tile_Type",
                schema: "mapgallery",
                table: "CampaignMapGalleryResource",
                columns: new[] { "CampaignMapGalleryId", "MapResourceTypeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CampaignMapStartPosition_Map",
                schema: "mapgallery",
                table: "CampaignMapStartPosition",
                column: "CampaignMapGalleryIndexId");

            migrationBuilder.CreateIndex(
                name: "UX_CampaignMapStartPosition_Map_X_Y",
                schema: "mapgallery",
                table: "CampaignMapStartPosition",
                columns: new[] { "CampaignMapGalleryIndexId", "XCoord", "YCoord" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Commands_CampaignMapTileId",
                schema: "units",
                table: "Commands",
                column: "CampaignMapTileId");

            migrationBuilder.CreateIndex(
                name: "IX_Commands_GameId",
                schema: "units",
                table: "Commands",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_Commands_OwnerPlayerId",
                schema: "units",
                table: "Commands",
                column: "OwnerPlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_CompiledUnitTemplate_OrganisationTagId",
                schema: "unitdesigns",
                table: "CompiledUnitTemplate",
                column: "OrganisationTagId");

            migrationBuilder.CreateIndex(
                name: "UX_CompiledUnitTemplateCapability_Template_Tag",
                schema: "unitdesigns",
                table: "CompiledUnitTemplateCapability",
                columns: new[] { "CompiledUnitTemplateId", "TagCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CompiledUnitTemplateComponent_Template",
                schema: "unitdesigns",
                table: "CompiledUnitTemplateComponent",
                column: "CompiledUnitTemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_ComponentSupersession_Successor",
                schema: "unitdesigns",
                table: "ComponentSupersession",
                column: "SuccessorComponentId");

            migrationBuilder.CreateIndex(
                name: "UX_ExperienceType_Code",
                schema: "technology",
                table: "ExperienceType",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_ExperienceType_DisplayName",
                schema: "technology",
                table: "ExperienceType",
                column: "DisplayName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_ExperienceType_SortOrder",
                schema: "technology",
                table: "ExperienceType",
                column: "SortOrder",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ForceOrderMovementSteps_CampaignMapTileId_IsCompleted",
                schema: "units",
                table: "ForceOrderMovementSteps",
                columns: new[] { "CampaignMapTileId", "IsCompleted" });

            migrationBuilder.CreateIndex(
                name: "IX_ForceOrderMovementSteps_ForceOrderId",
                schema: "units",
                table: "ForceOrderMovementSteps",
                column: "ForceOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_ForceOrderMovementSteps_ForceOrderId_StepIndex",
                schema: "units",
                table: "ForceOrderMovementSteps",
                columns: new[] { "ForceOrderId", "StepIndex" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ForceOrderParticipants_ForceOrderId",
                schema: "units",
                table: "ForceOrderParticipants",
                column: "ForceOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_ForceOrderParticipants_ForceOrderId_UnitInstanceId",
                schema: "units",
                table: "ForceOrderParticipants",
                columns: new[] { "ForceOrderId", "UnitInstanceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ForceOrderParticipants_UnitInstanceId",
                schema: "units",
                table: "ForceOrderParticipants",
                column: "UnitInstanceId");

            migrationBuilder.CreateIndex(
                name: "IX_ForceOrders_CommandId",
                schema: "units",
                table: "ForceOrders",
                column: "CommandId",
                filter: "[CommandId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ForceOrders_CommandId_OrderStatus",
                schema: "units",
                table: "ForceOrders",
                columns: new[] { "CommandId", "OrderStatus" },
                filter: "[CommandId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ForceOrders_DefendTargetStructureInstanceId",
                schema: "units",
                table: "ForceOrders",
                column: "DefendTargetStructureInstanceId");

            migrationBuilder.CreateIndex(
                name: "IX_ForceOrders_DefendTargetUnitInstanceId",
                schema: "units",
                table: "ForceOrders",
                column: "DefendTargetUnitInstanceId");

            migrationBuilder.CreateIndex(
                name: "IX_ForceOrders_GameId",
                schema: "units",
                table: "ForceOrders",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_ForceOrders_GameId_OrderStatus",
                schema: "units",
                table: "ForceOrders",
                columns: new[] { "GameId", "OrderStatus" });

            migrationBuilder.CreateIndex(
                name: "IX_ForceOrders_GameId_OrderType_OrderStatus",
                schema: "units",
                table: "ForceOrders",
                columns: new[] { "GameId", "OrderType", "OrderStatus" });

            migrationBuilder.CreateIndex(
                name: "IX_ForceOrders_GameId_UnitInstanceId_OrderStatus",
                schema: "units",
                table: "ForceOrders",
                columns: new[] { "GameId", "UnitInstanceId", "OrderStatus" });

            migrationBuilder.CreateIndex(
                name: "IX_ForceOrders_ResourceDefinitionId",
                schema: "units",
                table: "ForceOrders",
                column: "ResourceDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_ForceOrders_StructureInstanceId",
                schema: "units",
                table: "ForceOrders",
                column: "StructureInstanceId");

            migrationBuilder.CreateIndex(
                name: "IX_ForceOrders_TargetCampaignMapTileId",
                schema: "units",
                table: "ForceOrders",
                column: "TargetCampaignMapTileId");

            migrationBuilder.CreateIndex(
                name: "IX_ForceOrders_TradeSourceStructureInstanceId",
                schema: "units",
                table: "ForceOrders",
                column: "TradeSourceStructureInstanceId");

            migrationBuilder.CreateIndex(
                name: "IX_ForceOrders_TradeTargetStructureInstanceId",
                schema: "units",
                table: "ForceOrders",
                column: "TradeTargetStructureInstanceId");

            migrationBuilder.CreateIndex(
                name: "IX_ForceOrders_UnitInstanceId",
                schema: "units",
                table: "ForceOrders",
                column: "UnitInstanceId");

            migrationBuilder.CreateIndex(
                name: "IX_ForceOrders_UnitInstanceId_OrderStatus",
                schema: "units",
                table: "ForceOrders",
                columns: new[] { "UnitInstanceId", "OrderStatus" });

            migrationBuilder.CreateIndex(
                name: "UX_MapResourceCategory_Code",
                schema: "map",
                table: "MapResourceCategory",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_MapResourceDistributionScenario_Type_ScenarioNumber",
                schema: "map",
                table: "MapResourceDistributionScenario",
                columns: new[] { "MapResourceTypeId", "ScenarioNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MapResourceDistributionScenarioAmount_AssetId",
                schema: "map",
                table: "MapResourceDistributionScenarioAmount",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_MapResourceDistributionScenarioBiomeWeight_BiomeTypeId",
                schema: "map",
                table: "MapResourceDistributionScenarioBiomeWeight",
                column: "BiomeTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_MapResourceHabitat_BiomeTypeId",
                schema: "map",
                table: "MapResourceHabitat",
                column: "BiomeTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_MapResourceHabitat_CampaignMapGeographyTypeId",
                schema: "map",
                table: "MapResourceHabitat",
                column: "CampaignMapGeographyTypeId");

            migrationBuilder.CreateIndex(
                name: "UX_MapResourceHabitat_Type_Biome_Geography",
                schema: "map",
                table: "MapResourceHabitat",
                columns: new[] { "MapResourceTypeId", "BiomeTypeId", "CampaignMapGeographyTypeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MapResourceInstance_GameId",
                schema: "game",
                table: "MapResourceInstance",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_MapResourceInstance_MapResourceDistributionScenarioId",
                schema: "game",
                table: "MapResourceInstance",
                column: "MapResourceDistributionScenarioId");

            migrationBuilder.CreateIndex(
                name: "IX_MapResourceInstance_MapResourceTypeId",
                schema: "game",
                table: "MapResourceInstance",
                column: "MapResourceTypeId");

            migrationBuilder.CreateIndex(
                name: "UX_MapResourceInstance_Tile_Slot",
                schema: "game",
                table: "MapResourceInstance",
                columns: new[] { "CampaignMapId", "Slot" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_MapResourceInstance_Tile_Type",
                schema: "game",
                table: "MapResourceInstance",
                columns: new[] { "CampaignMapId", "MapResourceTypeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MapResourceInstanceAmount_AssetId",
                schema: "game",
                table: "MapResourceInstanceAmount",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_MapResourceInstanceAmount_GameId",
                schema: "game",
                table: "MapResourceInstanceAmount",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_MapResourceInstanceLayer_AssetId",
                schema: "game",
                table: "MapResourceInstanceLayer",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_MapResourceInstanceLayer_GameId",
                schema: "game",
                table: "MapResourceInstanceLayer",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_MapResourceType_Category_SortOrder",
                schema: "map",
                table: "MapResourceType",
                columns: new[] { "MapResourceCategoryId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "UX_MapResourceType_Code",
                schema: "map",
                table: "MapResourceType",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MapResourceTypeLayer_AssetId",
                schema: "map",
                table: "MapResourceTypeLayer",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_MapResourceTypeYield_AssetId",
                schema: "map",
                table: "MapResourceTypeYield",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_MovementHistory_CampaignMapTileId",
                schema: "units",
                table: "MovementHistory",
                column: "CampaignMapTileId");

            migrationBuilder.CreateIndex(
                name: "IX_MovementHistory_FromCampaignMapTileId",
                schema: "units",
                table: "MovementHistory",
                column: "FromCampaignMapTileId");

            migrationBuilder.CreateIndex(
                name: "IX_MovementHistory_GameId",
                schema: "units",
                table: "MovementHistory",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_MovementHistory_PlayerId",
                schema: "units",
                table: "MovementHistory",
                column: "PlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_MovementHistory_Turn_Sequence",
                schema: "units",
                table: "MovementHistory",
                columns: new[] { "PlayerTurnId", "TurnSequence" });

            migrationBuilder.CreateIndex(
                name: "IX_MovementHistory_Unit_Turn_Sequence",
                schema: "units",
                table: "MovementHistory",
                columns: new[] { "UnitInstanceId", "PlayerTurnId", "TurnSequence" });

            migrationBuilder.CreateIndex(
                name: "IX_MovementHistory_UnitTemplateId",
                schema: "units",
                table: "MovementHistory",
                column: "UnitTemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_PendingExperienceAccrual_ExperienceType",
                schema: "technology",
                table: "PendingExperienceAccrual",
                column: "ExperienceTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Player_UserId",
                schema: "game",
                table: "Player",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "UX_Player_Game_Demonym",
                schema: "game",
                table: "Player",
                columns: new[] { "GameId", "Demonym" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Player_Game_FactionColour",
                schema: "game",
                table: "Player",
                columns: new[] { "GameId", "FactionColour" },
                unique: true,
                filter: "[FactionColour] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_Player_Game_FactionName",
                schema: "game",
                table: "Player",
                columns: new[] { "GameId", "FactionName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Player_Game_PeopleName",
                schema: "game",
                table: "Player",
                columns: new[] { "GameId", "PeopleName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Player_Game_RulerName",
                schema: "game",
                table: "Player",
                columns: new[] { "GameId", "RulerName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Player_Game_RulerPortraitPath",
                schema: "game",
                table: "Player",
                columns: new[] { "GameId", "RulerPortraitPath" },
                unique: true,
                filter: "[RulerPortraitPath] <> ''");

            migrationBuilder.CreateIndex(
                name: "UX_Player_Game_User",
                schema: "game",
                table: "Player",
                columns: new[] { "GameId", "UserId" },
                unique: true,
                filter: "[UserId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerAssetProduction_Asset",
                schema: "assets",
                table: "PlayerAssetProduction",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerAssetProduction_Settlement",
                schema: "assets",
                table: "PlayerAssetProduction",
                column: "SettlementId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerAssetRoundTotal_Asset",
                schema: "assets",
                table: "PlayerAssetRoundTotal",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerAssetUsage_Asset",
                schema: "assets",
                table: "PlayerAssetUsage",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerBattleMap_BattleMapBiomeTypeId",
                schema: "game",
                table: "PlayerBattleMap",
                column: "BattleMapBiomeTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerBattleMap_BattleMapId",
                schema: "game",
                table: "PlayerBattleMap",
                column: "BattleMapId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerBattleMap_BattleMapIndexId",
                schema: "game",
                table: "PlayerBattleMap",
                column: "BattleMapIndexId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerBattleMap_BiomeTypeId",
                schema: "game",
                table: "PlayerBattleMap",
                column: "BiomeTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerBattleMap_FirstSeenOnTurnId",
                schema: "game",
                table: "PlayerBattleMap",
                column: "FirstSeenOnTurnId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerBattleMap_GameId",
                schema: "game",
                table: "PlayerBattleMap",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerBattleMap_LastSeenOnTurnId",
                schema: "game",
                table: "PlayerBattleMap",
                column: "LastSeenOnTurnId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerBattleMap_PlayerId_BattleMapIndexId",
                schema: "game",
                table: "PlayerBattleMap",
                columns: new[] { "PlayerId", "BattleMapIndexId" });

            migrationBuilder.CreateIndex(
                name: "IX_PlayerCampaignMap_BiomeTypeId",
                schema: "game",
                table: "PlayerCampaignMap",
                column: "BiomeTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerCampaignMap_CampaignMapGeographyTypeId",
                schema: "game",
                table: "PlayerCampaignMap",
                column: "CampaignMapGeographyTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerCampaignMap_CampaignMapId",
                schema: "game",
                table: "PlayerCampaignMap",
                column: "CampaignMapId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerCampaignMap_GameId",
                schema: "game",
                table: "PlayerCampaignMap",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerCampaignMap_PlayerId",
                schema: "game",
                table: "PlayerCampaignMap",
                column: "PlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerExtractionModifier_GameId",
                schema: "game",
                table: "PlayerExtractionModifier",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "UX_PlayerExtractionModifier_Player_Source_Method",
                schema: "game",
                table: "PlayerExtractionModifier",
                columns: new[] { "PlayerId", "SourceType", "SourceId", "ExtractionMethod" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlayerKnownForce_LastSeenCampaignMapTileId",
                schema: "game",
                table: "PlayerKnownForce",
                column: "LastSeenCampaignMapTileId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerKnownForce_LastSeenPlayerTurnId",
                schema: "game",
                table: "PlayerKnownForce",
                column: "LastSeenPlayerTurnId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerKnownForce_OwnerPlayerId",
                schema: "game",
                table: "PlayerKnownForce",
                column: "OwnerPlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerKnownForce_PlayerId",
                schema: "game",
                table: "PlayerKnownForce",
                column: "PlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerKnownForce_UnitTemplateId",
                schema: "game",
                table: "PlayerKnownForce",
                column: "UnitTemplateId");

            migrationBuilder.CreateIndex(
                name: "UX_PlayerKnownForce_Game_Player_Unit",
                schema: "game",
                table: "PlayerKnownForce",
                columns: new[] { "GameId", "PlayerId", "UnitInstanceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlayerKnownMapResource_GameId",
                schema: "game",
                table: "PlayerKnownMapResource",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerKnownMapResource_Instance",
                schema: "game",
                table: "PlayerKnownMapResource",
                column: "MapResourceInstanceId");

            migrationBuilder.CreateIndex(
                name: "UX_PlayerKnownMapResource_Player_Instance",
                schema: "game",
                table: "PlayerKnownMapResource",
                columns: new[] { "PlayerId", "MapResourceInstanceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlayerKnownStructure_CampaignMapTileId",
                schema: "game",
                table: "PlayerKnownStructure",
                column: "CampaignMapTileId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerKnownStructure_LastSeenPlayerTurnId",
                schema: "game",
                table: "PlayerKnownStructure",
                column: "LastSeenPlayerTurnId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerKnownStructure_OwnerPlayerId",
                schema: "game",
                table: "PlayerKnownStructure",
                column: "OwnerPlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerKnownStructure_PlayerId",
                schema: "game",
                table: "PlayerKnownStructure",
                column: "PlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerKnownStructure_StructureId",
                schema: "game",
                table: "PlayerKnownStructure",
                column: "StructureId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerKnownStructure_StructureInstanceId",
                schema: "game",
                table: "PlayerKnownStructure",
                column: "StructureInstanceId");

            migrationBuilder.CreateIndex(
                name: "UX_PlayerKnownStructure_Game_Player_Structure",
                schema: "game",
                table: "PlayerKnownStructure",
                columns: new[] { "GameId", "PlayerId", "StructureInstanceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlayerKnownTileAsset_AssetId",
                schema: "game",
                table: "PlayerKnownTileAsset",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerKnownTileAsset_CampaignMapId",
                schema: "game",
                table: "PlayerKnownTileAsset",
                column: "CampaignMapId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerKnownTileAsset_GameId",
                schema: "game",
                table: "PlayerKnownTileAsset",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "UX_PlayerKnownTileAsset_Player_Tile_Asset",
                schema: "game",
                table: "PlayerKnownTileAsset",
                columns: new[] { "PlayerId", "CampaignMapId", "AssetId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlayerLabourModifier_BiomeTypeId",
                schema: "game",
                table: "PlayerLabourModifier",
                column: "BiomeTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerLabourModifier_GameId",
                schema: "game",
                table: "PlayerLabourModifier",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "UX_PlayerLabourModifier_Player_Source_Biome",
                schema: "game",
                table: "PlayerLabourModifier",
                columns: new[] { "PlayerId", "SourceType", "SourceId", "BiomeTypeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlayerMapResourceModifier_BiomeTypeId",
                schema: "game",
                table: "PlayerMapResourceModifier",
                column: "BiomeTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerMapResourceModifier_CampaignMapGeographyTypeId",
                schema: "game",
                table: "PlayerMapResourceModifier",
                column: "CampaignMapGeographyTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerMapResourceModifier_GameId",
                schema: "game",
                table: "PlayerMapResourceModifier",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerMapResourceModifier_MapResourceTypeId",
                schema: "game",
                table: "PlayerMapResourceModifier",
                column: "MapResourceTypeId");

            migrationBuilder.CreateIndex(
                name: "UX_PlayerMapResourceModifier_Player_Source_Type_Target_Biome_Geography",
                schema: "game",
                table: "PlayerMapResourceModifier",
                columns: new[] { "PlayerId", "SourceType", "SourceId", "MapResourceTypeId", "Target", "BiomeTypeId", "CampaignMapGeographyTypeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlayerMapResourceSwitch_AssetId",
                schema: "game",
                table: "PlayerMapResourceSwitch",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerMapResourceSwitch_GameId",
                schema: "game",
                table: "PlayerMapResourceSwitch",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerMapResourceSwitch_MapResourceTypeId",
                schema: "game",
                table: "PlayerMapResourceSwitch",
                column: "MapResourceTypeId");

            migrationBuilder.CreateIndex(
                name: "UX_PlayerMapResourceSwitch_Player_Source_Kind_Type_Asset_Layer",
                schema: "game",
                table: "PlayerMapResourceSwitch",
                columns: new[] { "PlayerId", "SourceType", "SourceId", "Kind", "MapResourceTypeId", "AssetId", "LayerNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlayerMapResourceTypeKnowledge_GameId",
                schema: "game",
                table: "PlayerMapResourceTypeKnowledge",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerMapResourceTypeKnowledge_MapResourceTypeId",
                schema: "game",
                table: "PlayerMapResourceTypeKnowledge",
                column: "MapResourceTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerMilestone_Settlement",
                schema: "game",
                table: "PlayerMilestone",
                column: "SettlementId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerNotification_CampaignMapTileId",
                schema: "game",
                table: "PlayerNotification",
                column: "CampaignMapTileId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerNotification_Game_Player_Round",
                schema: "game",
                table: "PlayerNotification",
                columns: new[] { "GameId", "PlayerId", "RoundNumber" });

            migrationBuilder.CreateIndex(
                name: "IX_PlayerNotification_PlayerId",
                schema: "game",
                table: "PlayerNotification",
                column: "PlayerId");

            migrationBuilder.CreateIndex(
                name: "UX_PlayerNotification_Game_Player_Round_Type_Subject",
                schema: "game",
                table: "PlayerNotification",
                columns: new[] { "GameId", "PlayerId", "RoundNumber", "NotificationType", "SubjectType", "SubjectId", "CampaignMapTileId" },
                unique: true,
                filter: "[SubjectId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_PlayerOfficerRank_Player_Domain_Level",
                schema: "military",
                table: "PlayerOfficerRank",
                columns: new[] { "PlayerId", "MovementDomain", "Level" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlayerOrganisationStructure_TagId",
                schema: "military",
                table: "PlayerOrganisationStructure",
                column: "TagId");

            migrationBuilder.CreateIndex(
                name: "UX_PlayerOrganisationStructure_Player_Tag",
                schema: "military",
                table: "PlayerOrganisationStructure",
                columns: new[] { "PlayerId", "TagId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_PlayerOrganisationStructureTier_Structure_TierIndex",
                schema: "military",
                table: "PlayerOrganisationStructureTier",
                columns: new[] { "StructureId", "TierIndex" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlayerPopulationRation_AssetId",
                schema: "assets",
                table: "PlayerPopulationRation",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerPopulationRation_NationalityPlayerId",
                schema: "assets",
                table: "PlayerPopulationRation",
                column: "NationalityPlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerRelationship_Game",
                schema: "game",
                table: "PlayerRelationship",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerRelationship_OtherPlayerId",
                schema: "game",
                table: "PlayerRelationship",
                column: "OtherPlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerReport_FirstCampaignMapTileId",
                schema: "game",
                table: "PlayerReport",
                column: "FirstCampaignMapTileId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerReport_FirstWitnessOwnerPlayerId",
                schema: "game",
                table: "PlayerReport",
                column: "FirstWitnessOwnerPlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerReport_LastCampaignMapTileId",
                schema: "game",
                table: "PlayerReport",
                column: "LastCampaignMapTileId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerReport_Recipient_Turn",
                schema: "game",
                table: "PlayerReport",
                columns: new[] { "GameId", "RecipientPlayerId", "RaisedDuringPlayerTurnId" });

            migrationBuilder.CreateIndex(
                name: "IX_PlayerReport_RecipientPlayerId",
                schema: "game",
                table: "PlayerReport",
                column: "RecipientPlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerReport_SubjectBattleId",
                schema: "game",
                table: "PlayerReport",
                column: "SubjectBattleId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerReport_SubjectGroundHeldByPlayerId",
                schema: "game",
                table: "PlayerReport",
                column: "SubjectGroundHeldByPlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerReport_SubjectOwnerPlayerId",
                schema: "game",
                table: "PlayerReport",
                column: "SubjectOwnerPlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerReport_SubjectPreviousOwnerPlayerId",
                schema: "game",
                table: "PlayerReport",
                column: "SubjectPreviousOwnerPlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerReport_SubjectStructureId",
                schema: "game",
                table: "PlayerReport",
                column: "SubjectStructureId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerReport_SubjectStructureInstanceId",
                schema: "game",
                table: "PlayerReport",
                column: "SubjectStructureInstanceId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerReport_SubjectUnitTemplateId",
                schema: "game",
                table: "PlayerReport",
                column: "SubjectUnitTemplateId");

            migrationBuilder.CreateIndex(
                name: "UX_PlayerReport_Turn_Recipient_Battle",
                schema: "game",
                table: "PlayerReport",
                columns: new[] { "RaisedDuringPlayerTurnId", "RecipientPlayerId", "SubjectBattleId" },
                unique: true,
                filter: "[SubjectBattleId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_PlayerReport_Turn_Recipient_Structure",
                schema: "game",
                table: "PlayerReport",
                columns: new[] { "RaisedDuringPlayerTurnId", "RecipientPlayerId", "SubjectStructureInstanceId" },
                unique: true,
                filter: "[SubjectStructureInstanceId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_PlayerReport_Turn_Recipient_Subject_Track",
                schema: "game",
                table: "PlayerReport",
                columns: new[] { "RaisedDuringPlayerTurnId", "RecipientPlayerId", "SubjectUnitInstanceId", "TrackOrdinal" },
                unique: true,
                filter: "[SubjectUnitInstanceId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerReportPathTile_CampaignMapTileId",
                schema: "game",
                table: "PlayerReportPathTile",
                column: "CampaignMapTileId");

            migrationBuilder.CreateIndex(
                name: "UX_PlayerResearchModifier_Player_Source_Bucket",
                schema: "technology",
                table: "PlayerResearchModifier",
                columns: new[] { "PlayerId", "SourceType", "SourceId", "Bucket" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlayerResearchState_CurrentTechnologyId",
                schema: "technology",
                table: "PlayerResearchState",
                column: "CurrentTechnologyId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerResearchState_NextTechnologyId",
                schema: "technology",
                table: "PlayerResearchState",
                column: "NextTechnologyId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerSeenMapResource_CampaignMapId",
                schema: "game",
                table: "PlayerSeenMapResource",
                column: "CampaignMapId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerSeenMapResource_GameId",
                schema: "game",
                table: "PlayerSeenMapResource",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerSeenMapResource_MapResourceTypeId",
                schema: "game",
                table: "PlayerSeenMapResource",
                column: "MapResourceTypeId");

            migrationBuilder.CreateIndex(
                name: "UX_PlayerSeenMapResource_Player_Tile_Slot",
                schema: "game",
                table: "PlayerSeenMapResource",
                columns: new[] { "PlayerId", "CampaignMapId", "Slot" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlayerSpottedForce_Game_Player",
                schema: "game",
                table: "PlayerSpottedForce",
                columns: new[] { "GameId", "PlayerId" });

            migrationBuilder.CreateIndex(
                name: "IX_PlayerSpottedForce_SpottedOnPlayerTurnId",
                schema: "game",
                table: "PlayerSpottedForce",
                column: "SpottedOnPlayerTurnId");

            migrationBuilder.CreateIndex(
                name: "UX_PlayerSpottedForce_Player_Command",
                schema: "game",
                table: "PlayerSpottedForce",
                columns: new[] { "PlayerId", "CommandId" },
                unique: true,
                filter: "[CommandId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_PlayerSpottedForce_Player_Unit",
                schema: "game",
                table: "PlayerSpottedForce",
                columns: new[] { "PlayerId", "UnitInstanceId" },
                unique: true,
                filter: "[UnitInstanceId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerStrategicReservePolicy_Asset",
                schema: "assets",
                table: "PlayerStrategicReservePolicy",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerTechnology_DiscoveredFromPlayerId",
                schema: "technology",
                table: "PlayerTechnology",
                column: "DiscoveredFromPlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerTechnology_Game_Technology_Status",
                schema: "technology",
                table: "PlayerTechnology",
                columns: new[] { "GameId", "TechnologyId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_PlayerTechnology_Player_Status",
                schema: "technology",
                table: "PlayerTechnology",
                columns: new[] { "PlayerId", "Status" })
                .Annotation("SqlServer:Include", new[] { "DirectedPoints", "ExperiencePoints", "DiffusionPoints" });

            migrationBuilder.CreateIndex(
                name: "IX_PlayerTechnology_TechnologyId",
                schema: "technology",
                table: "PlayerTechnology",
                column: "TechnologyId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerTurn_PlayerId",
                schema: "turns",
                table: "PlayerTurn",
                column: "PlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerTurn_Queue_Player",
                schema: "turns",
                table: "PlayerTurn",
                columns: new[] { "TurnQueueId", "PlayerId" });

            migrationBuilder.CreateIndex(
                name: "IX_PlayerTurn_Queue_Round",
                schema: "turns",
                table: "PlayerTurn",
                columns: new[] { "TurnQueueId", "RoundNumber" });

            migrationBuilder.CreateIndex(
                name: "UX_PlayerTurn_OpenTurnPerQueue",
                schema: "turns",
                table: "PlayerTurn",
                column: "TurnQueueId",
                unique: true,
                filter: "[EndedAt] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerUnitDesignStates_UnitDesignId",
                schema: "unitdesigns",
                table: "PlayerUnitDesignStates",
                column: "UnitDesignId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerUnlockedAsset_Asset",
                schema: "assets",
                table: "PlayerUnlockedAsset",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerUnlockedAssetMetaCategory_AssetMetaCategory",
                schema: "assets",
                table: "PlayerUnlockedAssetMetaCategory",
                column: "AssetMetaCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerUnlockedBuilding_Building",
                schema: "settlement",
                table: "PlayerUnlockedBuilding",
                column: "BuildingId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerUnlockedComponent_UnitComponent",
                schema: "unitdesigns",
                table: "PlayerUnlockedComponent",
                column: "UnitComponentId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerUnlockedTemplate_UnitTemplate",
                schema: "unitdesigns",
                table: "PlayerUnlockedTemplate",
                column: "UnitTemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerUnusedExperience_ExperienceTypeId",
                schema: "technology",
                table: "PlayerUnusedExperience",
                column: "ExperienceTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerUnusedExperience_Game_ExperienceType",
                schema: "technology",
                table: "PlayerUnusedExperience",
                columns: new[] { "GameId", "ExperienceTypeId" });

            migrationBuilder.CreateIndex(
                name: "IX_PlayerYieldModifier_BiomeTypeId",
                schema: "game",
                table: "PlayerYieldModifier",
                column: "BiomeTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerYieldModifier_GameId",
                schema: "game",
                table: "PlayerYieldModifier",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "UX_PlayerYieldModifier_Player_Source_Resource_Biome",
                schema: "game",
                table: "PlayerYieldModifier",
                columns: new[] { "PlayerId", "SourceType", "SourceId", "Resource", "BiomeTypeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PopulationSegment_AssetId",
                schema: "assets",
                table: "PopulationSegment",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_PopulationSegment_NationalityPlayerId",
                schema: "assets",
                table: "PopulationSegment",
                column: "NationalityPlayerId");

            migrationBuilder.CreateIndex(
                name: "UX_PopulationSegment_Group",
                schema: "assets",
                table: "PopulationSegment",
                columns: new[] { "AssetBankId", "AssetId", "NationalityPlayerId", "ControlledSinceRound" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RefreshSession_ExpiresAt",
                schema: "auth",
                table: "RefreshSessions",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_RefreshSession_Family",
                schema: "auth",
                table: "RefreshSessions",
                column: "FamilyId");

            migrationBuilder.CreateIndex(
                name: "IX_RefreshSession_Game",
                schema: "auth",
                table: "RefreshSessions",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_RefreshSession_User",
                schema: "auth",
                table: "RefreshSessions",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "UX_RefreshSession_PreviousTokenHash",
                schema: "auth",
                table: "RefreshSessions",
                column: "PreviousTokenHash",
                unique: true,
                filter: "[PreviousTokenHash] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_RefreshSession_TokenHash",
                schema: "auth",
                table: "RefreshSessions",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ResearchHistory_Player_Round",
                schema: "technology",
                table: "ResearchHistory",
                columns: new[] { "PlayerId", "RoundNumber" });

            migrationBuilder.CreateIndex(
                name: "IX_ResearchHistory_PlayerTurnId",
                schema: "technology",
                table: "ResearchHistory",
                column: "PlayerTurnId");

            migrationBuilder.CreateIndex(
                name: "IX_SettlementBuilding_Building",
                schema: "settlement",
                table: "SettlementBuilding",
                column: "BuildingId");

            migrationBuilder.CreateIndex(
                name: "IX_SettlementBuilding_Settlement_Building",
                schema: "settlement",
                table: "SettlementBuilding",
                columns: new[] { "SettlementId", "BuildingId" });

            migrationBuilder.CreateIndex(
                name: "IX_SettlementExpansionTiles_CampaignMapId",
                schema: "settlement",
                table: "SettlementExpansionTiles",
                column: "CampaignMapId");

            migrationBuilder.CreateIndex(
                name: "UX_SettlementExpansionTile_Settlement_Order",
                schema: "settlement",
                table: "SettlementExpansionTiles",
                columns: new[] { "SettlementId", "ExpansionOrder" },
                unique: true,
                filter: "[ExpansionOrder] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_SettlementExpansionTile_Settlement_Tile",
                schema: "settlement",
                table: "SettlementExpansionTiles",
                columns: new[] { "SettlementId", "CampaignMapId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Settlements_FoundingPlayerId",
                schema: "settlement",
                table: "Settlements",
                column: "FoundingPlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_Settlements_ParentSettlementId",
                schema: "settlement",
                table: "Settlements",
                column: "ParentSettlementId");

            migrationBuilder.CreateIndex(
                name: "UX_Settlement_Game_Name",
                schema: "settlement",
                table: "Settlements",
                columns: new[] { "GameId", "Name" },
                unique: true,
                filter: "[Name] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_Settlement_StructureInstance",
                schema: "settlement",
                table: "Settlements",
                column: "StructureInstanceId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_StorageClass_Code",
                schema: "assets",
                table: "StorageClass",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_StorageClass_DisplayName",
                schema: "assets",
                table: "StorageClass",
                column: "DisplayName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StructureHistory_CampaignMapTileId",
                schema: "structure",
                table: "StructureHistory",
                column: "CampaignMapTileId");

            migrationBuilder.CreateIndex(
                name: "IX_StructureHistory_GameId",
                schema: "structure",
                table: "StructureHistory",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_StructureHistory_PlayerId",
                schema: "structure",
                table: "StructureHistory",
                column: "PlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_StructureHistory_PreviousOwnerPlayerId",
                schema: "structure",
                table: "StructureHistory",
                column: "PreviousOwnerPlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_StructureHistory_Structure_Turn_Sequence",
                schema: "structure",
                table: "StructureHistory",
                columns: new[] { "StructureInstanceId", "PlayerTurnId", "TurnSequence" });

            migrationBuilder.CreateIndex(
                name: "IX_StructureHistory_StructureId",
                schema: "structure",
                table: "StructureHistory",
                column: "StructureId");

            migrationBuilder.CreateIndex(
                name: "IX_StructureHistory_Turn_Sequence",
                schema: "structure",
                table: "StructureHistory",
                columns: new[] { "PlayerTurnId", "TurnSequence" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignStructureInstances_Game_Owner_BattleMap",
                schema: "game",
                table: "StructureInstances",
                columns: new[] { "GameId", "OwnedByPlayerId", "BattleMapTileId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignStructureInstances_Game_Owner_RemovedOn",
                schema: "game",
                table: "StructureInstances",
                columns: new[] { "GameId", "OwnedByPlayerId", "RemovedOnTurnId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignStructureInstances_Game_RemovedOn",
                schema: "game",
                table: "StructureInstances",
                columns: new[] { "GameId", "RemovedOnTurnId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignStructureInstances_Game_Tile",
                schema: "game",
                table: "StructureInstances",
                columns: new[] { "GameId", "CampaignMapTileId" });

            migrationBuilder.CreateIndex(
                name: "IX_StructureInstances_CampaignMapTileId_SlotType",
                schema: "game",
                table: "StructureInstances",
                columns: new[] { "CampaignMapTileId", "SlotType" },
                unique: true,
                filter: "[RemovedOnTurnId] IS NULL AND [BattleMapTileId] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_StructureInstances_OwnedByPlayerId",
                schema: "game",
                table: "StructureInstances",
                column: "OwnedByPlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_StructureInstances_StructureId",
                schema: "game",
                table: "StructureInstances",
                column: "StructureId");

            migrationBuilder.CreateIndex(
                name: "UX_CampaignStructureInstances_Active_BattleTile",
                schema: "game",
                table: "StructureInstances",
                column: "BattleMapTileId",
                unique: true,
                filter: "[RemovedOnTurnId] IS NULL AND [BattleMapTileId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_SupplySet_Code",
                schema: "assets",
                table: "SupplySet",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplySetAsset_Asset",
                schema: "assets",
                table: "SupplySetAsset",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_Tag_TagType",
                schema: "unitdesigns",
                table: "Tag",
                column: "TagType");

            migrationBuilder.CreateIndex(
                name: "UX_Tag_Code",
                schema: "unitdesigns",
                table: "Tag",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_TagType_Colour",
                schema: "unitdesigns",
                table: "TagType",
                column: "Colour",
                unique: true,
                filter: "[Colour] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_Technology_Code",
                schema: "technology",
                table: "Technology",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Technology_DisplayName",
                schema: "technology",
                table: "Technology",
                column: "DisplayName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Technology_Era_SortOrder",
                schema: "technology",
                table: "Technology",
                columns: new[] { "Era", "SortOrder" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyAcquisitionCost_Asset",
                schema: "technology",
                table: "TechnologyAcquisitionCost",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyExperienceType_ExperienceType",
                schema: "technology",
                table: "TechnologyExperienceType",
                column: "ExperienceTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyGrant_Target",
                schema: "technology",
                table: "TechnologyGrant",
                columns: new[] { "TargetType", "TargetId" });

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyMapResourceYieldGrant_BiomeTypeId",
                schema: "technology",
                table: "TechnologyMapResourceYieldGrant",
                column: "BiomeTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyMapResourceYieldGrant_CampaignMapGeographyTypeId",
                schema: "technology",
                table: "TechnologyMapResourceYieldGrant",
                column: "CampaignMapGeographyTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyMapResourceYieldGrant_MapResourceTypeId",
                schema: "technology",
                table: "TechnologyMapResourceYieldGrant",
                column: "MapResourceTypeId");

            migrationBuilder.CreateIndex(
                name: "UX_TechnologyMapResourceYieldGrant_Technology_Type_Biome_Geography",
                schema: "technology",
                table: "TechnologyMapResourceYieldGrant",
                columns: new[] { "TechnologyId", "MapResourceTypeId", "BiomeTypeId", "CampaignMapGeographyTypeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyPrerequisite_Prerequisite",
                schema: "technology",
                table: "TechnologyPrerequisite",
                column: "PrerequisiteTechnologyId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyRequirement_BiomeTypeId",
                schema: "technology",
                table: "TechnologyRequirement",
                column: "BiomeTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyRequirement_CampaignMapGeographyTypeId",
                schema: "technology",
                table: "TechnologyRequirement",
                column: "CampaignMapGeographyTypeId");

            migrationBuilder.CreateIndex(
                name: "UX_TechnologyRequirement_Technology_Kind_Biome_Geography",
                schema: "technology",
                table: "TechnologyRequirement",
                columns: new[] { "TechnologyId", "Kind", "BiomeTypeId", "CampaignMapGeographyTypeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyYieldModifierGrant_BiomeTypeId",
                schema: "technology",
                table: "TechnologyYieldModifierGrant",
                column: "BiomeTypeId");

            migrationBuilder.CreateIndex(
                name: "UX_TechnologyYieldModifierGrant_Technology_Resource_Biome",
                schema: "technology",
                table: "TechnologyYieldModifierGrant",
                columns: new[] { "TechnologyId", "Resource", "BiomeTypeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TemplateSupersession_Successor",
                schema: "unitdesigns",
                table: "TemplateSupersession",
                column: "SuccessorTemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_TileAsset_AssetId",
                schema: "game",
                table: "TileAsset",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_TileAsset_GameId",
                schema: "game",
                table: "TileAsset",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "UX_TileAsset_Tile_Asset",
                schema: "game",
                table: "TileAsset",
                columns: new[] { "CampaignMapId", "AssetId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TurnQueue_GameId",
                schema: "turns",
                table: "TurnQueue",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_TurnQueue_GameId_QueueType_IsCompleted",
                schema: "turns",
                table: "TurnQueue",
                columns: new[] { "GameId", "QueueType", "IsCompleted" });

            migrationBuilder.CreateIndex(
                name: "UX_TurnQueue_Battle",
                schema: "turns",
                table: "TurnQueue",
                column: "BattleId",
                unique: true,
                filter: "[BattleId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_TurnQueue_Campaign_Game_Active",
                schema: "turns",
                table: "TurnQueue",
                columns: new[] { "GameId", "QueueType" },
                unique: true,
                filter: "[QueueType] = 0 AND [BattleId] IS NULL AND [IsCompleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_TurnQueueParticipant_PlayerId",
                schema: "turns",
                table: "TurnQueueParticipant",
                column: "PlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_TurnQueueParticipant_TurnQueueId_IsActiveInLane_TurnOrder",
                schema: "turns",
                table: "TurnQueueParticipant",
                columns: new[] { "TurnQueueId", "IsActiveInLane", "TurnOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_TurnQueueParticipant_TurnQueueId_PlayerId",
                schema: "turns",
                table: "TurnQueueParticipant",
                columns: new[] { "TurnQueueId", "PlayerId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TurnQueueParticipant_TurnQueueId_Status",
                schema: "turns",
                table: "TurnQueueParticipant",
                columns: new[] { "TurnQueueId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_TurnQueueParticipant_TurnQueueId_TurnOrder",
                schema: "turns",
                table: "TurnQueueParticipant",
                columns: new[] { "TurnQueueId", "TurnOrder" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UnitComponent_ComponentType",
                schema: "unitdesigns",
                table: "UnitComponent",
                column: "ComponentType");

            migrationBuilder.CreateIndex(
                name: "UX_UnitComponent_Code",
                schema: "unitdesigns",
                table: "UnitComponent",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UnitComponentSlot_Body",
                schema: "unitdesigns",
                table: "UnitComponentSlot",
                column: "UnitComponentBodyId");

            migrationBuilder.CreateIndex(
                name: "UX_UnitComponentSlot_Body_Code",
                schema: "unitdesigns",
                table: "UnitComponentSlot",
                columns: new[] { "UnitComponentBodyId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UnitComponentSlotRule_Slot",
                schema: "unitdesigns",
                table: "UnitComponentSlotRule",
                column: "UnitComponentSlotId");

            migrationBuilder.CreateIndex(
                name: "IX_UnitComponentSupplyRequirement_SupplySet",
                schema: "unitdesigns",
                table: "UnitComponentSupplyRequirement",
                column: "SupplySetId");

            migrationBuilder.CreateIndex(
                name: "UX_UnitComponentSupplyRequirement_Component_SupplySet",
                schema: "unitdesigns",
                table: "UnitComponentSupplyRequirement",
                columns: new[] { "UnitComponentId", "SupplySetId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UnitComponentTag_Tag",
                schema: "unitdesigns",
                table: "UnitComponentTag",
                column: "TagId");

            migrationBuilder.CreateIndex(
                name: "IX_UnitComponentWeaponAmmunition_AssetId",
                schema: "unitdesigns",
                table: "UnitComponentWeaponAmmunition",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "UX_UnitComponentWeaponAmmunition_Weapon_Asset",
                schema: "unitdesigns",
                table: "UnitComponentWeaponAmmunition",
                columns: new[] { "UnitComponentWeaponId", "AssetId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_UnitComponentWeaponDomainModifier_Weapon_Domain",
                schema: "unitdesigns",
                table: "UnitComponentWeaponDomainModifier",
                columns: new[] { "UnitComponentWeaponId", "Domain" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UnitDesigns_GameId",
                schema: "unitdesigns",
                table: "UnitDesigns",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_UnitDesigns_PlayerId",
                schema: "unitdesigns",
                table: "UnitDesigns",
                column: "PlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_UnitInstances_BattleId",
                schema: "units",
                table: "UnitInstances",
                column: "BattleId",
                filter: "[BattleId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_UnitInstances_BuildingStructureInstanceId",
                schema: "units",
                table: "UnitInstances",
                column: "BuildingStructureInstanceId",
                unique: true,
                filter: "[BuildingStructureInstanceId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_UnitInstances_CampaignMapTileId",
                schema: "units",
                table: "UnitInstances",
                column: "CampaignMapTileId");

            migrationBuilder.CreateIndex(
                name: "IX_UnitInstances_CommandId",
                schema: "units",
                table: "UnitInstances",
                column: "CommandId",
                filter: "[CommandId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_UnitInstances_GameId",
                schema: "units",
                table: "UnitInstances",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_UnitInstances_HomeSettlementId",
                schema: "units",
                table: "UnitInstances",
                column: "HomeSettlementId",
                filter: "[HomeSettlementId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_UnitInstances_NationalityPlayerId",
                schema: "units",
                table: "UnitInstances",
                column: "NationalityPlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_UnitInstances_PlayerId",
                schema: "units",
                table: "UnitInstances",
                column: "PlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_UnitInstances_PopulationAssetId",
                schema: "units",
                table: "UnitInstances",
                column: "PopulationAssetId");

            migrationBuilder.CreateIndex(
                name: "IX_UnitInstances_UnitTemplateId",
                schema: "units",
                table: "UnitInstances",
                column: "UnitTemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_UnitTemplate_BodyComponent",
                schema: "unitdesigns",
                table: "UnitTemplate",
                column: "BodyComponentId");

            migrationBuilder.CreateIndex(
                name: "IX_UnitTemplate_GameId",
                schema: "unitdesigns",
                table: "UnitTemplate",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_UnitTemplate_PlayerId",
                schema: "unitdesigns",
                table: "UnitTemplate",
                column: "PlayerId");

            migrationBuilder.CreateIndex(
                name: "UX_UnitTemplate_Code",
                schema: "unitdesigns",
                table: "UnitTemplate",
                column: "Code",
                unique: true,
                filter: "[Code] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_UnitTemplateComponent_Component",
                schema: "unitdesigns",
                table: "UnitTemplateComponent",
                column: "UnitComponentId");

            migrationBuilder.CreateIndex(
                name: "IX_UnitTemplateComponent_Slot",
                schema: "unitdesigns",
                table: "UnitTemplateComponent",
                column: "UnitComponentSlotId");

            migrationBuilder.CreateIndex(
                name: "UX_UnitTemplateComponent_Template_Slot",
                schema: "unitdesigns",
                table: "UnitTemplateComponent",
                columns: new[] { "UnitTemplateId", "UnitComponentSlotId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserExternalLogins_UserId",
                schema: "auth",
                table: "UserExternalLogins",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "UX_UserExternalLogin_ProviderType_ProviderKey",
                schema: "auth",
                table: "UserExternalLogins",
                columns: new[] { "ProviderType", "ProviderKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_UserPermission_User_Permission",
                schema: "auth",
                table: "UserPermission",
                columns: new[] { "UserId", "Permission" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_Username",
                schema: "auth",
                table: "Users",
                column: "Username",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_AssetBank_Settlements_SettlementId",
                schema: "assets",
                table: "AssetBank",
                column: "SettlementId",
                principalSchema: "settlement",
                principalTable: "Settlements",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_AssetBank_UnitInstances_UnitInstanceId",
                schema: "assets",
                table: "AssetBank",
                column: "UnitInstanceId",
                principalSchema: "units",
                principalTable: "UnitInstances",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_BattleHistory_CampaignMap_CampaignMapTileId",
                schema: "battle",
                table: "BattleHistory",
                column: "CampaignMapTileId",
                principalSchema: "game",
                principalTable: "CampaignMap",
                principalColumn: "CampaignMapId");

            migrationBuilder.AddForeignKey(
                name: "FK_BattleMap_BattleMapIndex_BattleMapIndexId",
                schema: "battle",
                table: "BattleMap",
                column: "BattleMapIndexId",
                principalSchema: "battle",
                principalTable: "BattleMapIndex",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_BattleMapIndex_CampaignMap_CampaignMapId",
                schema: "battle",
                table: "BattleMapIndex",
                column: "CampaignMapId",
                principalSchema: "game",
                principalTable: "CampaignMap",
                principalColumn: "CampaignMapId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BattleUnit_UnitInstances_UnitInstanceId",
                schema: "battle",
                table: "BattleUnit",
                column: "UnitInstanceId",
                principalSchema: "units",
                principalTable: "UnitInstances",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_CampaignMap_Settlements_OwnedBySettlementId",
                schema: "game",
                table: "CampaignMap",
                column: "OwnedBySettlementId",
                principalSchema: "settlement",
                principalTable: "Settlements",
                principalColumn: "Id");

            PopulateNumbers(migrationBuilder);
            CreateDeleteTechnologyProcedure(migrationBuilder);
        }

        /// <summary>
        /// Fills util.Numbers with every value from 0 to 1,000,000.
        /// </summary>
        /// <remarks>
        /// Hand-written: EF cannot regenerate it from the model, so it must be carried over if the migrations are ever flattened again.
        /// </remarks>
        private static void PopulateNumbers(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                WITH
                    E1(n) AS (SELECT 1 FROM (VALUES (1),(1),(1),(1),(1),(1),(1),(1),(1),(1)) AS t(n)),
                    E2(n) AS (SELECT 1 FROM E1 a CROSS JOIN E1 b),
                    E4(n) AS (SELECT 1 FROM E2 a CROSS JOIN E2 b),
                    E8(n) AS (SELECT 1 FROM E4 a CROSS JOIN E4 b),
                    Tally(Id) AS
                    (
                        SELECT TOP (1000001) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) - 1
                        FROM E8
                    )
                INSERT INTO util.Numbers (Id)
                SELECT t.Id
                FROM Tally t;
                """);
        }

        /// <summary>
        /// Creates technology.DeleteTechnology, which removes a technology and everything that references it.
        /// </summary>
        /// <remarks>
        /// Hand-written: EF cannot regenerate it from the model, so it must be carried over if the migrations are ever flattened again.
        /// </remarks>
        private static void CreateDeleteTechnologyProcedure(MigrationBuilder migrationBuilder)
        {
            // EXEC gives CREATE PROCEDURE its own batch, which a generated migration script needs.
            migrationBuilder.Sql("""
                EXEC(N'CREATE OR ALTER PROCEDURE technology.DeleteTechnology
                    @Code nvarchar(100)
                AS
                BEGIN
                    SET NOCOUNT ON;
                    SET XACT_ABORT ON;

                    DECLARE @Id int = (SELECT Id FROM technology.Technology WHERE Code = @Code);

                    IF @Id IS NULL
                    BEGIN
                        THROW 50000, ''No technology has that code.'', 1;
                    END;

                    BEGIN TRANSACTION;

                    UPDATE technology.PlayerResearchState SET CurrentTechnologyId = NULL WHERE CurrentTechnologyId = @Id;
                    UPDATE technology.PlayerResearchState SET NextTechnologyId = NULL WHERE NextTechnologyId = @Id;
                    DELETE FROM technology.PlayerTechnology WHERE TechnologyId = @Id;

                    DELETE FROM technology.TechnologyExperienceType WHERE TechnologyId = @Id;
                    DELETE FROM technology.TechnologyGrant WHERE TechnologyId = @Id;
                    DELETE FROM technology.TechnologyYieldModifierGrant WHERE TechnologyId = @Id;
                    DELETE FROM technology.TechnologyMapResourceYieldGrant WHERE TechnologyId = @Id;
                    DELETE FROM technology.TechnologyOfficerRankGrant WHERE TechnologyId = @Id;
                    DELETE FROM technology.TechnologyPrerequisite WHERE TechnologyId = @Id OR PrerequisiteTechnologyId = @Id;
                    DELETE FROM technology.TechnologyRequirement WHERE TechnologyId = @Id;
                    DELETE FROM technology.TechnologyAcquisitionCost WHERE TechnologyId = @Id;

                    DELETE FROM technology.Technology WHERE Id = @Id;

                    COMMIT;
                END;');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS technology.DeleteTechnology;");

            migrationBuilder.DropForeignKey(
                name: "FK_CampaignMap_Player_FirstSeenByPlayerId",
                schema: "game",
                table: "CampaignMap");

            migrationBuilder.DropForeignKey(
                name: "FK_CampaignMap_Player_LastOwnedByPlayerId",
                schema: "game",
                table: "CampaignMap");

            migrationBuilder.DropForeignKey(
                name: "FK_CampaignMap_Player_LastVisitedByPlayerId",
                schema: "game",
                table: "CampaignMap");

            migrationBuilder.DropForeignKey(
                name: "FK_CampaignMap_Player_OccupiedByPlayerId",
                schema: "game",
                table: "CampaignMap");

            migrationBuilder.DropForeignKey(
                name: "FK_CampaignMap_Player_OwnedByPlayerId",
                schema: "game",
                table: "CampaignMap");

            migrationBuilder.DropForeignKey(
                name: "FK_Settlements_Player_FoundingPlayerId",
                schema: "settlement",
                table: "Settlements");

            migrationBuilder.DropForeignKey(
                name: "FK_StructureInstances_Player_OwnedByPlayerId",
                schema: "game",
                table: "StructureInstances");

            migrationBuilder.DropForeignKey(
                name: "FK_CampaignMap_Settlements_OwnedBySettlementId",
                schema: "game",
                table: "CampaignMap");

            migrationBuilder.DropTable(
                name: "AssetBankBalance",
                schema: "assets");

            migrationBuilder.DropTable(
                name: "BackgroundProcessing",
                schema: "system");

            migrationBuilder.DropTable(
                name: "BattleHistory",
                schema: "battle");

            migrationBuilder.DropTable(
                name: "BattleMovementHistory",
                schema: "battle");

            migrationBuilder.DropTable(
                name: "BattleMovementWitness",
                schema: "battle");

            migrationBuilder.DropTable(
                name: "BattleParticipant",
                schema: "battle");

            migrationBuilder.DropTable(
                name: "BattleUnit",
                schema: "battle");

            migrationBuilder.DropTable(
                name: "BuildingStorageGrant",
                schema: "settlement");

            migrationBuilder.DropTable(
                name: "CampaignMapClaim",
                schema: "game");

            migrationBuilder.DropTable(
                name: "CampaignMapDepletion",
                schema: "game");

            migrationBuilder.DropTable(
                name: "CampaignMapGalleryResource",
                schema: "mapgallery");

            migrationBuilder.DropTable(
                name: "CampaignMapStartPosition",
                schema: "mapgallery");

            migrationBuilder.DropTable(
                name: "CompiledDesignStats",
                schema: "unitdesigns");

            migrationBuilder.DropTable(
                name: "CompiledUnitTemplateCapability",
                schema: "unitdesigns");

            migrationBuilder.DropTable(
                name: "CompiledUnitTemplateComponent",
                schema: "unitdesigns");

            migrationBuilder.DropTable(
                name: "ComponentSupersession",
                schema: "unitdesigns");

            migrationBuilder.DropTable(
                name: "ForceOrderMovementSteps",
                schema: "units");

            migrationBuilder.DropTable(
                name: "ForceOrderParticipants",
                schema: "units");

            migrationBuilder.DropTable(
                name: "GameConfiguration",
                schema: "game");

            migrationBuilder.DropTable(
                name: "MapResourceDistributionScenarioAmount",
                schema: "map");

            migrationBuilder.DropTable(
                name: "MapResourceDistributionScenarioBiomeWeight",
                schema: "map");

            migrationBuilder.DropTable(
                name: "MapResourceHabitat",
                schema: "map");

            migrationBuilder.DropTable(
                name: "MapResourceInstanceAmount",
                schema: "game");

            migrationBuilder.DropTable(
                name: "MapResourceInstanceLayer",
                schema: "game");

            migrationBuilder.DropTable(
                name: "MapResourceTypeLayer",
                schema: "map");

            migrationBuilder.DropTable(
                name: "MapResourceTypeYield",
                schema: "map");

            migrationBuilder.DropTable(
                name: "MovementHistory",
                schema: "units");

            migrationBuilder.DropTable(
                name: "Numbers",
                schema: "util");

            migrationBuilder.DropTable(
                name: "PendingExperienceAccrual",
                schema: "technology");

            migrationBuilder.DropTable(
                name: "PlayerAssetProduction",
                schema: "assets");

            migrationBuilder.DropTable(
                name: "PlayerAssetRoundTotal",
                schema: "assets");

            migrationBuilder.DropTable(
                name: "PlayerAssetUsage",
                schema: "assets");

            migrationBuilder.DropTable(
                name: "PlayerBattleMap",
                schema: "game");

            migrationBuilder.DropTable(
                name: "PlayerCampaignMap",
                schema: "game");

            migrationBuilder.DropTable(
                name: "PlayerEdicts",
                schema: "game");

            migrationBuilder.DropTable(
                name: "PlayerExtractionModifier",
                schema: "game");

            migrationBuilder.DropTable(
                name: "PlayerKnownForce",
                schema: "game");

            migrationBuilder.DropTable(
                name: "PlayerKnownMapResource",
                schema: "game");

            migrationBuilder.DropTable(
                name: "PlayerKnownStructure",
                schema: "game");

            migrationBuilder.DropTable(
                name: "PlayerKnownTileAsset",
                schema: "game");

            migrationBuilder.DropTable(
                name: "PlayerLabourModifier",
                schema: "game");

            migrationBuilder.DropTable(
                name: "PlayerMapResourceModifier",
                schema: "game");

            migrationBuilder.DropTable(
                name: "PlayerMapResourceSwitch",
                schema: "game");

            migrationBuilder.DropTable(
                name: "PlayerMapResourceTypeKnowledge",
                schema: "game");

            migrationBuilder.DropTable(
                name: "PlayerMilestone",
                schema: "game");

            migrationBuilder.DropTable(
                name: "PlayerNotification",
                schema: "game");

            migrationBuilder.DropTable(
                name: "PlayerOfficerRank",
                schema: "military");

            migrationBuilder.DropTable(
                name: "PlayerOrganisationStructureTier",
                schema: "military");

            migrationBuilder.DropTable(
                name: "PlayerPopulationRation",
                schema: "assets");

            migrationBuilder.DropTable(
                name: "PlayerRelationship",
                schema: "game");

            migrationBuilder.DropTable(
                name: "PlayerReportPathTile",
                schema: "game");

            migrationBuilder.DropTable(
                name: "PlayerResearchModifier",
                schema: "technology");

            migrationBuilder.DropTable(
                name: "PlayerResearchState",
                schema: "technology");

            migrationBuilder.DropTable(
                name: "PlayerSeenMapResource",
                schema: "game");

            migrationBuilder.DropTable(
                name: "PlayerSpottedForce",
                schema: "game");

            migrationBuilder.DropTable(
                name: "PlayerStrategicReservePolicy",
                schema: "assets");

            migrationBuilder.DropTable(
                name: "PlayerTechnology",
                schema: "technology");

            migrationBuilder.DropTable(
                name: "PlayerUnitDesignStates",
                schema: "unitdesigns");

            migrationBuilder.DropTable(
                name: "PlayerUnlockedAsset",
                schema: "assets");

            migrationBuilder.DropTable(
                name: "PlayerUnlockedAssetMetaCategory",
                schema: "assets");

            migrationBuilder.DropTable(
                name: "PlayerUnlockedBuilding",
                schema: "settlement");

            migrationBuilder.DropTable(
                name: "PlayerUnlockedComponent",
                schema: "unitdesigns");

            migrationBuilder.DropTable(
                name: "PlayerUnlockedTemplate",
                schema: "unitdesigns");

            migrationBuilder.DropTable(
                name: "PlayerUnusedExperience",
                schema: "technology");

            migrationBuilder.DropTable(
                name: "PlayerYieldModifier",
                schema: "game");

            migrationBuilder.DropTable(
                name: "PopulationSegment",
                schema: "assets");

            migrationBuilder.DropTable(
                name: "RefreshSessions",
                schema: "auth");

            migrationBuilder.DropTable(
                name: "ResearchHistory",
                schema: "technology");

            migrationBuilder.DropTable(
                name: "SettlementBuilding",
                schema: "settlement");

            migrationBuilder.DropTable(
                name: "SettlementExpansionTiles",
                schema: "settlement");

            migrationBuilder.DropTable(
                name: "SettlementPopulationChange",
                schema: "settlement");

            migrationBuilder.DropTable(
                name: "StructureHistory",
                schema: "structure");

            migrationBuilder.DropTable(
                name: "SupplySetAsset",
                schema: "assets");

            migrationBuilder.DropTable(
                name: "TechnologyAcquisitionCost",
                schema: "technology");

            migrationBuilder.DropTable(
                name: "TechnologyExperienceType",
                schema: "technology");

            migrationBuilder.DropTable(
                name: "TechnologyGrant",
                schema: "technology");

            migrationBuilder.DropTable(
                name: "TechnologyMapResourceYieldGrant",
                schema: "technology");

            migrationBuilder.DropTable(
                name: "TechnologyOfficerRankGrant",
                schema: "technology");

            migrationBuilder.DropTable(
                name: "TechnologyPrerequisite",
                schema: "technology");

            migrationBuilder.DropTable(
                name: "TechnologyRequirement",
                schema: "technology");

            migrationBuilder.DropTable(
                name: "TechnologyYieldModifierGrant",
                schema: "technology");

            migrationBuilder.DropTable(
                name: "TemplateSupersession",
                schema: "unitdesigns");

            migrationBuilder.DropTable(
                name: "TileAsset",
                schema: "game");

            migrationBuilder.DropTable(
                name: "TurnQueueParticipant",
                schema: "turns");

            migrationBuilder.DropTable(
                name: "UnitComponentArmour",
                schema: "unitdesigns");

            migrationBuilder.DropTable(
                name: "UnitComponentSlotRule",
                schema: "unitdesigns");

            migrationBuilder.DropTable(
                name: "UnitComponentSupplyRequirement",
                schema: "unitdesigns");

            migrationBuilder.DropTable(
                name: "UnitComponentTag",
                schema: "unitdesigns");

            migrationBuilder.DropTable(
                name: "UnitComponentWeaponAmmunition",
                schema: "unitdesigns");

            migrationBuilder.DropTable(
                name: "UnitComponentWeaponDomainModifier",
                schema: "unitdesigns");

            migrationBuilder.DropTable(
                name: "UnitTemplateComponent",
                schema: "unitdesigns");

            migrationBuilder.DropTable(
                name: "UserExternalLogins",
                schema: "auth");

            migrationBuilder.DropTable(
                name: "UserPermission",
                schema: "auth");

            migrationBuilder.DropTable(
                name: "CampaignMapGallery",
                schema: "mapgallery");

            migrationBuilder.DropTable(
                name: "CompiledUnitTemplate",
                schema: "unitdesigns");

            migrationBuilder.DropTable(
                name: "ForceOrders",
                schema: "units");

            migrationBuilder.DropTable(
                name: "BattleMap",
                schema: "battle");

            migrationBuilder.DropTable(
                name: "MapResourceInstance",
                schema: "game");

            migrationBuilder.DropTable(
                name: "PlayerOrganisationStructure",
                schema: "military");

            migrationBuilder.DropTable(
                name: "PlayerReport",
                schema: "game");

            migrationBuilder.DropTable(
                name: "UnitDesigns",
                schema: "unitdesigns");

            migrationBuilder.DropTable(
                name: "AssetBank",
                schema: "assets");

            migrationBuilder.DropTable(
                name: "Building",
                schema: "settlement");

            migrationBuilder.DropTable(
                name: "ExperienceType",
                schema: "technology");

            migrationBuilder.DropTable(
                name: "Technology",
                schema: "technology");

            migrationBuilder.DropTable(
                name: "SupplySet",
                schema: "assets");

            migrationBuilder.DropTable(
                name: "UnitComponentWeapon",
                schema: "unitdesigns");

            migrationBuilder.DropTable(
                name: "UnitComponentSlot",
                schema: "unitdesigns");

            migrationBuilder.DropTable(
                name: "CampaignMapGalleryIndex",
                schema: "mapgallery");

            migrationBuilder.DropTable(
                name: "BattleMapBiomes",
                schema: "map");

            migrationBuilder.DropTable(
                name: "BattleMapIndex",
                schema: "battle");

            migrationBuilder.DropTable(
                name: "MapResourceDistributionScenario",
                schema: "map");

            migrationBuilder.DropTable(
                name: "Tag",
                schema: "unitdesigns");

            migrationBuilder.DropTable(
                name: "PlayerTurn",
                schema: "turns");

            migrationBuilder.DropTable(
                name: "UnitInstances",
                schema: "units");

            migrationBuilder.DropTable(
                name: "UnitComponentBody",
                schema: "unitdesigns");

            migrationBuilder.DropTable(
                name: "MapResourceType",
                schema: "map");

            migrationBuilder.DropTable(
                name: "TagType",
                schema: "unitdesigns");

            migrationBuilder.DropTable(
                name: "TurnQueue",
                schema: "turns");

            migrationBuilder.DropTable(
                name: "Asset",
                schema: "assets");

            migrationBuilder.DropTable(
                name: "Commands",
                schema: "units");

            migrationBuilder.DropTable(
                name: "UnitTemplate",
                schema: "unitdesigns");

            migrationBuilder.DropTable(
                name: "MapResourceCategory",
                schema: "map");

            migrationBuilder.DropTable(
                name: "Battle",
                schema: "battle");

            migrationBuilder.DropTable(
                name: "AssetGroup",
                schema: "assets");

            migrationBuilder.DropTable(
                name: "StorageClass",
                schema: "assets");

            migrationBuilder.DropTable(
                name: "UnitComponent",
                schema: "unitdesigns");

            migrationBuilder.DropTable(
                name: "AssetCategory",
                schema: "assets");

            migrationBuilder.DropTable(
                name: "AssetMetaCategory",
                schema: "assets");

            migrationBuilder.DropTable(
                name: "Player",
                schema: "game");

            migrationBuilder.DropTable(
                name: "Users",
                schema: "auth");

            migrationBuilder.DropTable(
                name: "Settlements",
                schema: "settlement");

            migrationBuilder.DropTable(
                name: "StructureInstances",
                schema: "game");

            migrationBuilder.DropTable(
                name: "CampaignMap",
                schema: "game");

            migrationBuilder.DropTable(
                name: "Structures",
                schema: "structure");

            migrationBuilder.DropTable(
                name: "CampaignBiomes",
                schema: "map");

            migrationBuilder.DropTable(
                name: "CampaignGeography",
                schema: "map");

            migrationBuilder.DropTable(
                name: "GameIndex",
                schema: "game");
        }
    }
}
