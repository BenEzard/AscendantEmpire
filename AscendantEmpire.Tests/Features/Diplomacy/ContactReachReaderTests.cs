using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Diplomacy.Services;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums;
using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Diplomacy;

/// <summary>
/// Tests for <see cref="ContactReachReader"/>, which gathers who stands and who holds land around a tile.
/// </summary>
/// <remarks>
/// What counts as reach is pinned in <see cref="ContactReachRulesTests"/>. Sight is substituted, since working it out is the field of view service's own business.
/// </remarks>
[TestFixture]
internal class ContactReachReaderTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 10;
    private const int _UNMET_PLAYER_ID = 11;
    private const int _MAP_OFFSET_ID = 100;
    private const int _MAP_SIZE = 5;

    private IFieldOfViewService _fieldOfViewService = null!;
    private ContactReachReader _reader = null!;

    [SetUp]
    public void SetUp()
    {
        _fieldOfViewService = Substitute.For<IFieldOfViewService>();
        GivenSightOf();

        _reader = new ContactReachReader(
            new PlayerRelationshipReader(),
            new SpottedForceReader(),
            new SightDataReader(),
            _fieldOfViewService,
            NullLogger<ContactReachReader>.Instance);
    }

    [Test, Description("The edges of a wrapping map join, so a Force on the last column stands beside one on the first.")]
    public async Task ShouldReachAcrossTheEdgeOfAWrappingMapAsync()
    {
        await SeedMapAsync(wraps: true);
        await AddSpottedForceAsync(x: 4, y: 2);

        Assert.That(await ReachFromAsync(x: 0, y: 2), Is.EquivalentTo(new[] { _UNMET_PLAYER_ID }));
    }

    [Test, Description("On a map that does not wrap the far column is the whole map away.")]
    public async Task ShouldNotReachAcrossTheEdgeOfAMapThatDoesNotWrapAsync()
    {
        await SeedMapAsync(wraps: false);
        await AddSpottedForceAsync(x: 4, y: 2);

        Assert.That(await ReachFromAsync(x: 0, y: 2), Is.Empty);
    }

    [Test, Description("Contact is made from the same tile or the next one, not from as far as the Player can see.")]
    public async Task ShouldNotReachAForceTwoTilesAwayAsync()
    {
        await SeedMapAsync(wraps: false);
        await AddSpottedForceAsync(x: 2, y: 2);

        Assert.That(await ReachFromAsync(x: 0, y: 2), Is.Empty);
    }

    [Test, Description("A Force sharing the tile is as close as anybody can be.")]
    public async Task ShouldReachAForceOnTheSameTileAsync()
    {
        await SeedMapAsync(wraps: false);
        await AddSpottedForceAsync(x: 2, y: 2);

        Assert.That(await ReachFromAsync(x: 2, y: 2), Is.EquivalentTo(new[] { _UNMET_PLAYER_ID }));
    }

    [TestCase(true, Description = "Owned land in Sight is somebody to meet.")]
    [TestCase(false, Description = "The same land out of Sight gives nothing away.")]
    public async Task ShouldReachThroughOwnedLandOnlyWhileItIsInSightAsync(bool isInSight)
    {
        await SeedMapAsync(wraps: false);

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            CampaignMap tile = await context.CampaignMaps.SingleAsync(candidate => candidate.CampaignMapId == TileId(1, 2));
            tile.OwnedByPlayerId = _UNMET_PLAYER_ID;
            await context.SaveChangesAsync();
        }

        if (isInSight)
        {
            GivenSightOf(TileId(1, 2));
        }

        Assert.That(await ReachFromAsync(x: 0, y: 2), Is.EquivalentTo(isInSight ? new[] { _UNMET_PLAYER_ID } : []));
    }

    [TestCase(null, true, Description = "A standing Structure is somebody to meet.")]
    [TestCase(3, false, Description = "A Structure that is gone leaves nobody behind to talk to.")]
    public async Task ShouldReachThroughAStructureOnlyWhileItStandsAsync(int? removedOnTurnId, bool isReached)
    {
        await SeedMapAsync(wraps: false);

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.StructureInstances.Add(new StructureInstance
            {
                GameId = _GAME_ID,
                CampaignMapTileId = TileId(1, 2),
                StructureId = 1,
                OwnedByPlayerId = _UNMET_PLAYER_ID,
                RemovedOnTurnId = removedOnTurnId
            });

            await context.SaveChangesAsync();
        }

        GivenSightOf(TileId(1, 2));

        Assert.That(await ReachFromAsync(x: 0, y: 2), Is.EquivalentTo(isReached ? new[] { _UNMET_PLAYER_ID } : []));
    }

    [Test, Description("A claim is only a hope of owning the tile, so nobody is there to meet.")]
    public async Task ShouldNotReachThroughATileThatIsOnlyClaimedAsync()
    {
        await SeedMapAsync(wraps: false);
        GivenSightOf(TileId(1, 2));

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            CampaignMap tile = await context.CampaignMaps.SingleAsync(candidate => candidate.CampaignMapId == TileId(1, 2));
            tile.HasClaims = true;
            context.CampaignMapClaims.Add(new CampaignMapClaim { CampaignMapId = tile.CampaignMapId, PlayerId = _UNMET_PLAYER_ID });
            await context.SaveChangesAsync();
        }

        Assert.That(await ReachFromAsync(x: 0, y: 2), Is.Empty);
    }

    [Test, Description("Sight is the costly part of the read and the toolbar is built on every click, so it is only worked out when there is land to judge.")]
    public async Task ShouldNotWorkOutSightWhenNoUnmetPlayersLandIsAdjacentAsync()
    {
        await SeedMapAsync(wraps: false);
        await AddSpottedForceAsync(x: 1, y: 2);

        await ReachFromAsync(x: 0, y: 2);

        await _fieldOfViewService.DidNotReceiveWithAnyArgs().GetPlayerFieldOfViewAsync(default, default, default!, default);
    }

    private async Task<IReadOnlySet<int>> ReachFromAsync(int x, int y)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        IReadOnlyDictionary<int, IReadOnlySet<int>> reach = await _reader.GetPlayersInReachAsync(context, _GAME_ID, _PLAYER_ID, [TileId(x, y)]);

        return reach.TryGetValue(TileId(x, y), out IReadOnlySet<int>? players) ? players : new HashSet<int>();
    }

    private void GivenSightOf(params int[] campaignMapTileIds)
    {
        var observer = new SightObserver
        {
            Id = 1,
            RecordType = RecordType.Unit,
            PlayerId = _PLAYER_ID,
            Location = new Coord(0, 0),
            BaseSightRange = 1,
            Detection = 0,
            HealthyTroops = 1,
            UnitTemplateId = 1
        };

        SightTerrain[] seen = [.. campaignMapTileIds.Select(tileId => new SightTerrain
        {
            CampaignMapId = tileId,
            X = 0,
            Y = 0,
            BiomeType = BiomeType.Grassland,
            GeographyType = CampaignMapGeographyType.Flat,
            DoesBlockSight = false,
            RelativeElevation = 0,
            GeographyName = "Flat",
            GeographyMovementCost = 1,
            BiomeName = "Grassland",
            BiomeMovementCost = 1,
            BiomeIsWater = false,
            GeographyIsWater = false,
            BiomeIsTraversable = true,
            GeographyIsTraversable = true
        })];

        _fieldOfViewService.GetPlayerFieldOfViewAsync(_GAME_ID, _PLAYER_ID, Arg.Any<CampaignMapGeometry>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<IReadOnlyCollection<ObserverFieldOfView>>.Succeed([new ObserverFieldOfView(observer, seen)]));
    }

    private static int TileId(int x, int y)
    {
        return _MAP_OFFSET_ID + x + (y * _MAP_SIZE);
    }

    private async Task AddSpottedForceAsync(int x, int y)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.UnitInstances.Add(TestUnits.WithCommand(new UnitInstance
        {
            Id = 50,
            GameId = _GAME_ID,
            PlayerId = _UNMET_PLAYER_ID,
            CampaignMapTileId = TileId(x, y),
            UnitTemplateId = 1,
            InitialStrength = 10,
            HealthyCount = 10
        }));

        context.PlayerSpottedForces.Add(new PlayerSpottedForce { GameId = _GAME_ID, PlayerId = _PLAYER_ID, CommandId = TestUnits.OwnCommandIdOf(50), SpottedAtRound = 1 });

        await context.SaveChangesAsync();
    }

    private async Task SeedMapAsync(bool wraps)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var game = new GameIndex
        {
            Id = _GAME_ID,
            GameName = "Reach",
            NumberOfPlayers = 2,
            CreationStatus = GameCreationStatus.SetupComplete,
            PlayStatus = GamePlayStatus.InProgress,
            CreatedAt = DateTimeOffset.UtcNow,
            GenerationSeed = 1,
            BattleMapSize = 50,
            CampaignMapOffsetId = _MAP_OFFSET_ID,
            MapWidth = _MAP_SIZE,
            MapHeight = _MAP_SIZE,
            HorizontalWrap = wraps,
            VerticalWrap = wraps
        };

        context.GameIndex.Add(game);
        context.Players.AddRange(BuildPlayer(_PLAYER_ID), BuildPlayer(_UNMET_PLAYER_ID));

        CampaignBiome grassland = SeededBiomes.BuildAllExcept().Single(biome => biome.BiomeTypeId == BiomeType.Grassland);
        CampaignGeography flat = SeededGeographies.BuildAll().Single(geography => geography.CampaignMapGeographyTypeId == CampaignMapGeographyType.Flat);

        foreach (int position in Enumerable.Range(0, _MAP_SIZE * _MAP_SIZE))
        {
            context.CampaignMaps.Add(new CampaignMap
            {
                CampaignMapId = _MAP_OFFSET_ID + position,
                GameId = _GAME_ID,
                XCoord = position % _MAP_SIZE,
                YCoord = position / _MAP_SIZE,
                BiomeTypeId = BiomeType.Grassland,
                CampaignMapGeographyTypeId = CampaignMapGeographyType.Flat,
                Biome = grassland,
                Geography = flat,
                Game = game,
                FirstVisitor = null,
                LastVisitor = null,
                OwnedBy = null
            });
        }

        await context.SaveChangesAsync();
    }

    private static Player BuildPlayer(int id)
    {
        return new Player
        {
            Id = id,
            GameId = _GAME_ID,
            RulerTitle = "King",
            RulerName = $"Ruler {id}",
            FactionName = $"Faction {id}",
            PeopleName = $"People {id}",
            Demonym = $"Person {id}",
            Language = "Language",
            RulerPortraitPath = Player.DEFAULT_RULER_PORTRAIT_PATH,
            Status = PlayerStatus.Active
        };
    }
}
