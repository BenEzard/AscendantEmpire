using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.Biomes.Services;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Settlements.Handlers;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.BackendContracts.Settlements.GetSettlementTerritory;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Entities.Structures;
using AscendantEmpire.Domain.Enums;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.Domain.Enums.Structures;
using AscendantEmpire.FrontendContracts.Settlements.GetSettlementTerritory;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Settlements;

/// <summary>
/// Tests for <see cref="GetSettlementTerritoryHandler"/>: which tiles the Territory page shows, where it puts them, and how much of each the fog lets through.
/// </summary>
/// <remarks>
/// <para>
/// On the in-memory tier: the handler's own reads are LINQ only. Geometry, terrain and sight are substituted, as in <c>GetTileSustenanceHandlerTests</c>, since the sight
/// rules have their own tests and all this handler asks of them is which tiles are in view. Yields come from the real <see cref="PlayerYieldValueReader"/>.
/// </para>
/// <para>
/// The map is 7 x 7 Grassland (Forage 400, Wood 4). The Player's village stands at (3, 3) and owns the 3 x 3 block around it unless a test says otherwise.
/// </para>
/// </remarks>
[TestFixture]
internal class GetSettlementTerritoryHandlerTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 2;
    private const int _RIVAL_ID = 3;
    private const int _SETTLEMENT_ID = 1;
    private const int _MAP_SIZE = 7;
    private const int _VILLAGE_X = 3;
    private const int _VILLAGE_Y = 3;

    private ISightDataReader _sightDataReader = null!;
    private IFieldOfViewService _fieldOfViewService = null!;

    [SetUp]
    public async Task SetUpAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.CampaignBiomes.Add(new CampaignBiome
            {
                BiomeTypeId = BiomeType.Grassland,
                Name = "Grassland",
                MovementCost = 1m,
                IsTraversable = true,
                MapEditorHtmlColor = "#7cb342",
                BaseForageValue = ScaledAmount.FromWhole(400).RawValue,
                BaseWoodValue = ScaledAmount.FromWhole(4).RawValue
            });

            await context.SaveChangesAsync();
        }

        _sightDataReader = Substitute.For<ISightDataReader>();
        UseGeometry(wrapsHorizontally: false);

        _sightDataReader
            .GetTerrainAsync(Arg.Any<AscendantEmpireContext>(), _GAME_ID, Arg.Any<IEnumerable<int>>(), Arg.Any<CancellationToken>())
            .Returns(call => (IReadOnlyDictionary<(int X, int Y), SightTerrain>)call.ArgAt<IEnumerable<int>>(2)
                .Distinct()
                .Select(id => BuildTerrain(id))
                .ToDictionary(terrain => (terrain.X, terrain.Y)));

        _fieldOfViewService = Substitute.For<IFieldOfViewService>();
        SetSeenTiles();
    }

    [Test, Description("A village owning the 3 x 3 block around it is shown with the ring of tiles it could take next, laid out around its own tile.")]
    public async Task ShouldReturnTheTerritoryAndTheRingAroundItWhenTheVillageOwnsItsBlockAsync()
    {
        await SeedAsync();

        SettlementTerritory territory = await HandleAsync();

        Assert.Multiple(() =>
        {
            Assert.That(territory.Tiles, Has.Count.EqualTo(25));
            Assert.That(territory.Tiles.Count(tile => tile.IsTerritory), Is.EqualTo(9));
            Assert.That(territory.Tiles.Select(tile => tile.OffsetX).Distinct(), Is.EquivalentTo(new[] { -2, -1, 0, 1, 2 }));
            Assert.That(Tile(territory, 0, 0).IsTerritory, Is.True);
            Assert.That(Tile(territory, 2, 2).IsTerritory, Is.False);
        });
    }

    [Test, Description("Territory is not a square once a tile is added outside the radius, so the ring has to follow the shape the tiles actually make.")]
    public async Task ShouldFollowTheTerritorysShapeWhenATileLiesOutsideTheBlockAsync()
    {
        await SeedAsync(extraOwnedTile: (5, 3));

        SettlementTerritory territory = await HandleAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Tile(territory, 2, 0).IsTerritory, Is.True);
            Assert.That(Tile(territory, 3, 0).IsTerritory, Is.False, "The ring extends past the added tile.");
            Assert.That(territory.Tiles.Any(tile => tile.OffsetX == 3 && tile.OffsetY == -2), Is.False, "Nothing is added beyond one step of a territory tile.");
        });
    }

    [Test, Description("A village beside a wrapping edge owns ground on the far side of the map, which has to be drawn beside it rather than across the grid.")]
    public async Task ShouldMeasureOffsetsTheShortWayRoundWhenTheMapWrapsAsync()
    {
        UseGeometry(wrapsHorizontally: true);
        await SeedAsync(villageX: 0);

        SettlementTerritory territory = await HandleAsync();

        ISettlementTerritoryTile farSide = territory.Tiles.Single(tile => tile.X == _MAP_SIZE - 1 && tile.Y == _VILLAGE_Y);

        Assert.Multiple(() =>
        {
            Assert.That(farSide.OffsetX, Is.EqualTo(-1));
            Assert.That(farSide.IsTerritory, Is.True);
            Assert.That(territory.Tiles.Single(tile => tile.X == _MAP_SIZE - 2 && tile.Y == _VILLAGE_Y).OffsetX, Is.EqualTo(-2));
        });
    }

    [Test, Description("Territory is the Player's own ground, so it is shown in full even where nothing of theirs is watching it.")]
    public async Task ShouldShowTerritoryInFullWhenNothingWatchesItAsync()
    {
        await SeedAsync();

        ISettlementTerritoryTile village = Tile(await HandleAsync(), 0, 0);

        Assert.Multiple(() =>
        {
            Assert.That(village.IsObserved, Is.False);
            Assert.That(village.BiomeTypeId, Is.EqualTo(BiomeType.Grassland));
            Assert.That(village.OwnerPlayerId, Is.EqualTo(_PLAYER_ID));
            Assert.That(village.Structures.Single().SettlementName, Is.EqualTo("Ravenhold"));
            Assert.That(village.Yields!.Forage, Is.EqualTo(400m));
            Assert.That(village.Yields.IsEstimated, Is.False, "Managed land never depletes, so its yield is known without watching it.");
        });
    }

    [Test, Description("Ground the Player has never been to says nothing about itself, here as on the campaign map.")]
    public async Task ShouldShowNothingOfARingTileWhenItHasNeverBeenExploredAsync()
    {
        await SeedAsync();

        ISettlementTerritoryTile unexplored = Tile(await HandleAsync(), 2, 2);

        Assert.Multiple(() =>
        {
            Assert.That(unexplored.IsExplored, Is.False);
            Assert.That(unexplored.BiomeTypeId, Is.Null);
            Assert.That(unexplored.Rivers, Is.Null);
            Assert.That(unexplored.Yields, Is.Null);
        });
    }

    [Test, Description("Explored ground out of sight shows what the Player remembers of it, but not who holds it or what stands on it now, and its food is only an estimate.")]
    public async Task ShouldShowRememberedTerrainOnlyWhenARingTileIsExploredButOutOfSightAsync()
    {
        await SeedAsync(exploredRingTile: (5, 3), rivalTowerTile: (5, 3));

        ISettlementTerritoryTile remembered = Tile(await HandleAsync(), 2, 0);

        Assert.Multiple(() =>
        {
            Assert.That(remembered.BiomeTypeId, Is.EqualTo(BiomeType.Grassland));
            Assert.That(remembered.OwnerPlayerId, Is.Null);
            Assert.That(remembered.Structures, Is.Empty);
            Assert.That(remembered.Yields!.Forage, Is.EqualTo(400m));
            Assert.That(remembered.Yields.IsEstimated, Is.True);
        });
    }

    [Test, Description("A ring tile in sight shows the full picture: who holds it, and what stands on it.")]
    public async Task ShouldShowTheHolderAndStructuresWhenARingTileIsInSightAsync()
    {
        await SeedAsync(exploredRingTile: (5, 3), rivalTowerTile: (5, 3));
        SetSeenTiles((5, 3));

        ISettlementTerritoryTile seen = Tile(await HandleAsync(), 2, 0);

        Assert.Multiple(() =>
        {
            Assert.That(seen.IsObserved, Is.True);
            Assert.That(seen.OwnerPlayerId, Is.EqualTo(_RIVAL_ID));
            Assert.That(seen.Structures.Single().StructureCode, Is.EqualTo("wooden-watch-tower"));
            Assert.That(seen.Yields!.IsEstimated, Is.False);
        });
    }

    [Test, Description("A rival's Settlement is reported as not found rather than refused, so the endpoint cannot be used to learn where a rival's Settlements are.")]
    public async Task ShouldReportNotFoundWhenTheSettlementIsARivalsAsync()
    {
        await SeedAsync(ownerPlayerId: _RIVAL_ID);

        ServiceResult<SettlementTerritory> result = await CreateHandler().Handle(new GetSettlementTerritoryRequest(_GAME_ID, _PLAYER_ID, _SETTLEMENT_ID), CancellationToken.None);

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
    }

    [TestCase(1, 3, 7, false, -2, Description = "Off a non-wrapping axis the offset is the plain difference.")]
    [TestCase(6, 0, 7, true, -1, Description = "Across a wrapping edge the short way round is one step back, not six forward.")]
    [TestCase(0, 6, 7, true, 1, Description = "And the same in the other direction.")]
    public void ShouldMeasureTheShorterWayRound(int value, int origin, int size, bool wraps, int expected)
    {
        Assert.That(GetSettlementTerritoryHandler.GetOffset(value, origin, size, wraps), Is.EqualTo(expected));
    }

    private GetSettlementTerritoryHandler CreateHandler()
    {
        return new GetSettlementTerritoryHandler(
            NullLogger<GetSettlementTerritoryHandler>.Instance,
            DbFactory,
            _sightDataReader,
            _fieldOfViewService,
            new PlayerYieldValueReader(),
            new CampaignRiverReader());
    }

    private async Task<SettlementTerritory> HandleAsync()
    {
        ServiceResult<SettlementTerritory> result = await CreateHandler().Handle(new GetSettlementTerritoryRequest(_GAME_ID, _PLAYER_ID, _SETTLEMENT_ID), CancellationToken.None);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        return result.SuccessValue!;
    }

    private static ISettlementTerritoryTile Tile(SettlementTerritory territory, int offsetX, int offsetY)
    {
        return territory.Tiles.Single(tile => tile.OffsetX == offsetX && tile.OffsetY == offsetY);
    }

    private void UseGeometry(bool wrapsHorizontally)
    {
        _sightDataReader
            .GetGeometryAsync(Arg.Any<AscendantEmpireContext>(), _GAME_ID, Arg.Any<CancellationToken>())
            .Returns(new CampaignMapGeometry(CampaignMapOffsetId: 1, Width: _MAP_SIZE, Height: _MAP_SIZE, WrapsHorizontally: wrapsHorizontally, WrapsVertically: false));
    }

    /// <summary>Has the field-of-view service report one Force of the Player's seeing exactly the given tiles.</summary>
    private void SetSeenTiles(params (int X, int Y)[] coords)
    {
        var observer = new SightObserver
        {
            Id = 1,
            RecordType = RecordType.Unit,
            PlayerId = _PLAYER_ID,
            Location = new Coord(0, 0),
            BaseSightRange = 0,
            Detection = 0
        };

        IReadOnlyCollection<ObserverFieldOfView> fieldsOfView = [new ObserverFieldOfView(observer, [.. coords.Select(coord => BuildTerrain(TileId(coord.X, coord.Y)))])];

        _fieldOfViewService
            .GetPlayerFieldOfViewAsync(_GAME_ID, _PLAYER_ID, Arg.Any<CampaignMapGeometry>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<IReadOnlyCollection<ObserverFieldOfView>>.Succeed(fieldsOfView));
    }

    /// <summary>
    /// A 7 x 7 world map with a finished village whose block of tiles it owns, plus whatever the test adds.
    /// </summary>
    private async Task SeedAsync(
        int villageX = _VILLAGE_X,
        int ownerPlayerId = _PLAYER_ID,
        (int X, int Y)? extraOwnedTile = null,
        (int X, int Y)? exploredRingTile = null,
        (int X, int Y)? rivalTowerTile = null)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        HashSet<(int X, int Y)> owned = [];

        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                owned.Add(((villageX + dx + _MAP_SIZE) % _MAP_SIZE, _VILLAGE_Y + dy));
            }
        }

        if (extraOwnedTile is { } extra)
        {
            owned.Add(extra);
        }

        for (int y = 0; y < _MAP_SIZE; y++)
        {
            for (int x = 0; x < _MAP_SIZE; x++)
            {
                bool isOwned = owned.Contains((x, y));
                bool isRivals = rivalTowerTile == (x, y);

                context.CampaignMaps.Add(new CampaignMap
                {
                    CampaignMapId = TileId(x, y),
                    GameId = _GAME_ID,
                    XCoord = x,
                    YCoord = y,
                    BiomeTypeId = BiomeType.Grassland,
                    CampaignMapGeographyTypeId = CampaignMapGeographyType.Flat,
                    OwnedByPlayerId = isOwned ? ownerPlayerId : isRivals ? _RIVAL_ID : null,
                    OwnedBySettlementId = isOwned ? _SETTLEMENT_ID : null,
                    Biome = null!,
                    Geography = null!,
                    Game = null!,
                    FirstVisitor = null,
                    LastVisitor = null,
                    OwnedBy = null
                });
            }
        }

        if (exploredRingTile is { } explored)
        {
            context.PlayerCampaignMaps.Add(new PlayerCampaignMap
            {
                GameId = _GAME_ID,
                PlayerId = _PLAYER_ID,
                CampaignMapId = TileId(explored.X, explored.Y),
                XCoord = explored.X,
                YCoord = explored.Y,
                BiomeTypeId = BiomeType.Grassland,
                CampaignMapGeographyTypeId = CampaignMapGeographyType.Flat,
                FirstSeenOnTurnId = 1,
                CampaignMap = null!,
                Biome = null!,
                Geography = null!,
                Game = null!,
                Player = null!
            });
        }

        context.Structures.AddRange(CatalogueRow(30, "village"), CatalogueRow(32, "wooden-watch-tower"));

        context.StructureInstances.Add(Instance(40, structureId: 30, TileId(villageX, _VILLAGE_Y), ownerPlayerId));

        if (rivalTowerTile is { } tower)
        {
            context.StructureInstances.Add(Instance(41, structureId: 32, TileId(tower.X, tower.Y), _RIVAL_ID));
        }

        context.Settlements.Add(new Settlement
        {
            Id = _SETTLEMENT_ID,
            GameId = _GAME_ID,
            StructureInstanceId = 40,
            FoundingPlayerId = ownerPlayerId,
            Name = "Ravenhold",
            Tier = SettlementTier.Village,
            Population = 0,
            FoundedOnRoundNumber = 1,
            FoundedOnTurnId = 1
        });

        await context.SaveChangesAsync();
    }

    private static int TileId(int x, int y)
    {
        return 1 + (y * _MAP_SIZE) + x;
    }

    private static SightTerrain BuildTerrain(int campaignMapId)
    {
        int position = campaignMapId - 1;

        return new SightTerrain
        {
            CampaignMapId = campaignMapId,
            X = position % _MAP_SIZE,
            Y = position / _MAP_SIZE,
            BiomeType = BiomeType.Grassland,
            GeographyType = CampaignMapGeographyType.Flat,
            DoesBlockSight = false,
            RelativeElevation = 0,
            GeographyName = "Flat",
            GeographyMovementCost = 1m,
            BiomeName = "Grassland",
            BiomeMovementCost = 1m,
            BiomeIsWater = false,
            GeographyIsWater = false,
            BiomeIsTraversable = true,
            GeographyIsTraversable = true
        };
    }

    private static Structure CatalogueRow(int id, string code)
    {
        return new Structure
        {
            Id = id,
            Code = code,
            Name = code,
            RecordTypeId = (int)RecordType.Structure,
            RequiresSlotType = TileSlotType.Primary,
            AllowedPositions = PositionOnTile.WholeTile,
            CanBeBuiltOnCampaignMap = true,
            CanBeBuiltOnBattleMap = false,
            DualMapBuildTrigger = false,
            BuildPointsRequired = 1_000,
            SightRange = 1,
            SightDirection = DetectionDirection.FullRadius,
            Asserts = StructureAssertion.Owned,
            MapImagePath = $"{code}.png",
            FullImagePath = $"{code}.png"
        };
    }

    private static StructureInstance Instance(int id, int structureId, int tileId, int ownerPlayerId)
    {
        return new StructureInstance
        {
            Id = id,
            GameId = _GAME_ID,
            CampaignMapTileId = tileId,
            StructureId = structureId,
            SlotType = TileSlotType.Primary,
            Position = PositionOnTile.WholeTile,
            OwnedByPlayerId = ownerPlayerId,
            CreatedOnTurnId = 1,
            BuildPointsProgress = 1_000
        };
    }
}
