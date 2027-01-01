using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Maps.MapResources;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Modifiers;
using AscendantEmpire.Domain.Enums.Notifications;
using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.Tests.Features.Maps.CampaignMaps;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Tests.Features.Maps.MapResources;

/// <summary>
/// Tests for <see cref="PlayerMapResourceDiscoveryService"/>: which tiles are searched, by whom, and what a find writes.
/// </summary>
/// <remarks>
/// In-memory: LINQ reads and adds only. Every Likelihood is 0 or 1, or is searched over many Rounds, so no test depends on where a draw falls; the draw itself is pinned
/// by <see cref="MapResourceDiscoveryRulesTests"/>.
/// </remarks>
[TestFixture]
internal sealed class PlayerMapResourceDiscoveryServiceTests : InMemoryTestBase
{
    private const int _GAME_ID = 7;
    private const int _PLAYER_ID = 101;
    private const int _OTHER_PLAYER_ID = 102;
    private const int _ROUND = 3;
    private const int _UNIT_ID = 1;
    private const int _CATEGORY_ID = 1;

    private const int _DEPOSIT_X = 5;
    private const int _DEPOSIT_Y = 4;

    private SightTerrainGrid _grid = null!;
    private PlayerMapResourceDiscoveryService _service = null!;

    [SetUp]
    public async Task SetUpAsync()
    {
        _grid = new SightTerrainGrid(new CampaignMapGeometry(CampaignMapOffsetId: 100, Width: 10, Height: 8, WrapsHorizontally: false, WrapsVertically: false));
        _service = new PlayerMapResourceDiscoveryService(new FakeSightDataReader(_grid));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.GameIndex.Add(new GameIndex
        {
            Id = _GAME_ID,
            GameName = "Discovery",
            NumberOfPlayers = 2,
            CreationStatus = GameCreationStatus.SetupComplete,
            PlayStatus = GamePlayStatus.InProgress,
            CreatedAt = DateTimeOffset.UtcNow,
            GenerationSeed = 99,
            BattleMapSize = TestGameSettings.MINIMUM_BATTLE_MAP_SIZE
        });

        await context.SaveChangesAsync();
    }

    #region What is searched
    [Test, Description("A tile in sight gives up a Found on sight type at once, and any other only by its roll, but never one that is locked or exhausted.")]
    public async Task ShouldDiscoverWhatIsInSightAsync([Values] bool isFoundOnSight, [Values(0, 1)] int likelihood, [Values] bool isLocked, [Values] bool isExhausted)
    {
        int typeId = await AddTypeAsync(isFoundOnSight, likelihood, isLocked);
        await AddInstanceAsync(typeId, quantity: isExhausted ? 0 : 1_000);

        await DiscoverForRoundAsync(_ROUND, OwnUnitOnDeposit());

        Assert.That((await ReadKnownAsync()).Count, Is.EqualTo(!isLocked && !isExhausted && (isFoundOnSight || likelihood == 1) ? 1 : 0));
    }

    [Test, Description("A Settlement finds what is on a tile it works out of sight, and the Player's map remembers it there.")]
    public async Task ShouldDiscoverOnAWorkedTileOutOfSightAsync([Values] SettlementExpansionStatus status)
    {
        int typeId = await AddTypeAsync(isFoundOnSight: false, likelihood: 1);
        await AddInstanceAsync(typeId);
        await AddSettlementAsync(x: 0, y: 0, workedStatus: status);

        await DiscoverForRoundAsync(_ROUND);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        int expected = status == SettlementExpansionStatus.Planned ? 0 : 1;

        using (Assert.EnterMultipleScope())
        {
            Assert.That((await ReadKnownAsync()).Count, Is.EqualTo(expected));
            Assert.That(await context.PlayerSeenMapResources.CountAsync(seen => seen.PlayerId == _PLAYER_ID && seen.CampaignMapId == DepositTileId && seen.MapResourceTypeId == typeId), Is.EqualTo(expected));
        }
    }

    [Test, Description("Units on a Settlement tile add nothing to a roll, since the Settlement searches for itself, but still see what is obvious.")]
    public async Task ShouldLeaveUnitsOnASettlementTileOutOfRollsAsync([Values] bool isFoundOnSight)
    {
        int typeId = await AddTypeAsync(isFoundOnSight, likelihood: 1);
        await AddInstanceAsync(typeId);
        await AddSettlementAsync(x: _DEPOSIT_X - 1, y: _DEPOSIT_Y, workedStatus: SettlementExpansionStatus.Planned);

        await DiscoverForRoundAsync(_ROUND, SightTestData.Unit(_UNIT_ID, _PLAYER_ID, _DEPOSIT_X - 1, _DEPOSIT_Y, sightRange: 1));

        Assert.That((await ReadKnownAsync()).Count, Is.EqualTo(isFoundOnSight ? 1 : 0));
    }

    [Test, Description("What another Player's Observer sees is not discovered by this one, even in one coalition.")]
    public async Task ShouldCreditOnlyTheObserversOwnerAsync()
    {
        await AddInstanceAsync(await AddTypeAsync(isFoundOnSight: true));

        await DiscoverForRoundAsync(
            _ROUND,
            SightTestData.Unit(_UNIT_ID, _PLAYER_ID, x: 0, y: 0, sightRange: 1),
            SightTestData.Unit(_UNIT_ID + 1, _OTHER_PLAYER_ID, _DEPOSIT_X, _DEPOSIT_Y, sightRange: 1));

        Assert.That((await ReadKnownAsync()).Select(known => known.PlayerId), Is.EqualTo(new[] { _OTHER_PLAYER_ID }));
    }

    [Test, Description("A step searches only the tiles the moved Units can see.")]
    public async Task ShouldSearchOnlyWhatTheMovedUnitsSeeOnAStepAsync()
    {
        int typeId = await AddTypeAsync(isFoundOnSight: true);
        int seenByMover = await AddInstanceAsync(typeId);
        await AddInstanceAsync(typeId, x: 0, y: 0);

        SightObserver bystander = SightTestData.Unit(_UNIT_ID + 1, _PLAYER_ID, x: 0, y: 0, sightRange: 1);

        await DiscoverOnStepAsync(OwnUnitOnDeposit(), bystander);

        Assert.That((await ReadKnownAsync()).Select(known => known.MapResourceInstanceId), Is.EqualTo(new[] { seenByMover }));
    }

    [Test, Description("Modifiers to a type and to its category add together for every layer, and one to another type, another category or another Player does nothing.")]
    public async Task ShouldAddTypeAndCategoryModifiersAsync([Values] bool isForType, [Values] bool isForCategory, [Values] bool isBuried)
    {
        int typeId = await AddTypeAsync(isFoundOnSight: false, likelihood: isBuried ? 0 : 1, layers: isBuried ? 2 : 0);
        await AddInstanceAsync(typeId, quantity: isBuried ? null : 1_000, layerQuantities: isBuried ? [0, 1_000] : null);

        // The base is certain, and it takes both halves of the penalty to make it impossible, so neither outcome rests on where the draw falls.
        await AddLikelihoodModifiersAsync(
            (_PLAYER_ID, isForType ? typeId : typeId + 1, null),
            (_PLAYER_ID, null, isForCategory ? _CATEGORY_ID : _CATEGORY_ID + 1),
            (_OTHER_PLAYER_ID, typeId, null));

        int instances = await DiscoverManyRoundsAsync();

        Assert.That(instances, Is.EqualTo(isForType && isForCategory ? 0 : 1));
    }

    [Test, Description("A locked type, or a locked layer, is found once the Player holds the switch that opens it.")]
    public async Task ShouldFindWhatASwitchUnlocksAsync([Values] bool isLayer, [Values] bool isUnlocked)
    {
        int typeId = await AddTypeAsync(isFoundOnSight: false, likelihood: 1, isLocked: !isLayer, layers: 2, isSecondLayerLocked: isLayer);
        await AddInstanceAsync(typeId, quantity: null, layerQuantities: [0, 1_000]);

        if (isUnlocked)
        {
            await using AscendantEmpireContext seeding = await DbFactory.CreateDbContextAsync();
            seeding.PlayerMapResourceSwitches.Add(new PlayerMapResourceSwitch
            {
                GameId = _GAME_ID,
                PlayerId = _PLAYER_ID,
                SourceType = ModifierSourceType.Technology,
                SourceId = 1,
                Kind = isLayer ? MapResourceSwitchKind.SurveyLayer : MapResourceSwitchKind.Discovery,
                MapResourceTypeId = typeId,
                LayerNumber = isLayer ? 2 : null,
                IsEnabled = true
            });
            await seeding.SaveChangesAsync();
        }

        await DiscoverForRoundAsync(_ROUND, OwnUnitOnDeposit());

        Assert.That(await ReadKnownAsync(), Has.Count.EqualTo(isUnlocked ? 1 : 0));
    }
    #endregion

    #region What a find writes
    [Test, Description("The first find of a type fills in the Round it was first seen, whether or not the type was already researched, and later finds leave it alone.")]
    public async Task ShouldRecordWhenATypeWasFirstSeenAsync([Values] bool isAlreadyResearched)
    {
        int typeId = await AddTypeAsync(isFoundOnSight: true);
        await AddInstanceAsync(typeId);
        await AddInstanceAsync(typeId, x: 0, y: 0);

        if (isAlreadyResearched)
        {
            await using AscendantEmpireContext seeding = await DbFactory.CreateDbContextAsync();
            seeding.PlayerMapResourceTypeKnowledge.Add(new PlayerMapResourceTypeKnowledge { GameId = _GAME_ID, PlayerId = _PLAYER_ID, MapResourceTypeId = typeId, ResearchedOnRound = 1 });
            await seeding.SaveChangesAsync();
        }

        await DiscoverForRoundAsync(_ROUND, OwnUnitOnDeposit());
        await DiscoverForRoundAsync(_ROUND + 1, SightTestData.Unit(_UNIT_ID, _PLAYER_ID, x: 0, y: 0, sightRange: 1));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        PlayerMapResourceTypeKnowledge knowledge = await context.PlayerMapResourceTypeKnowledge.SingleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That((await ReadKnownAsync()).Count, Is.EqualTo(2));
            Assert.That(knowledge.FirstSeenOnRound, Is.EqualTo(_ROUND));
            Assert.That(knowledge.ResearchedOnRound, Is.EqualTo(isAlreadyResearched ? 1 : null));
        }
    }

    [Test, Description("A find in sight goes on the Player's map at once, so it stays there if the Observer moves on or dies before the map is read.")]
    public async Task ShouldRememberAFindInSightAsync()
    {
        int typeId = await AddTypeAsync(isFoundOnSight: true);
        await AddInstanceAsync(typeId);

        await DiscoverForRoundAsync(_ROUND, OwnUnitOnDeposit());

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        PlayerSeenMapResource seen = await context.PlayerSeenMapResources.SingleAsync();

        Assert.That((seen.PlayerId, seen.CampaignMapId, seen.MapResourceTypeId), Is.EqualTo((_PLAYER_ID, DepositTileId, typeId)));
    }

    [Test, Description("Running a pass again adds nothing.")]
    public async Task ShouldAddNothingWhenThePassIsRepeatedAsync()
    {
        await AddInstanceAsync(await AddTypeAsync(isFoundOnSight: true));

        await DiscoverForRoundAsync(_ROUND, OwnUnitOnDeposit());
        await DiscoverForRoundAsync(_ROUND, OwnUnitOnDeposit());

        Assert.That((await ReadKnownAsync()).Count, Is.EqualTo(1));
    }

    [Test, Description("A deposit is recorded down to the layer it was found through, and later down to the next once that one is worked out.")]
    public async Task ShouldRecordTheLayerADepositWasFoundThroughAsync()
    {
        int typeId = await AddTypeAsync(isFoundOnSight: false, likelihood: 0, layers: 3);
        int instanceId = await AddInstanceAsync(typeId, quantity: null, layerQuantities: [0, 1_000, 1_000]);

        await DiscoverForRoundAsync(_ROUND, OwnUnitOnDeposit());
        PlayerKnownMapResource first = (await ReadKnownAsync()).Single();

        await WorkOutLayerAsync(instanceId, layerNumber: 2);

        await DiscoverForRoundAsync(_ROUND + 1, OwnUnitOnDeposit());
        PlayerKnownMapResource second = (await ReadKnownAsync()).Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(first.DeepestLayerSurveyed, Is.EqualTo(2));
            Assert.That(second.DeepestLayerSurveyed, Is.EqualTo(3));
            Assert.That(second.DiscoveredOnRound, Is.EqualTo(_ROUND));
        }
    }
    #endregion

    [Test, Description("A Found on sight type is announced only in the pass that first finds it, with every tile it was found on, while a rolled find is always announced.")]
    public async Task ShouldAnnounceFindsAsync([Values] bool isFoundOnSight)
    {
        int typeId = await AddTypeAsync(isFoundOnSight, likelihood: 1);
        await AddInstanceAsync(typeId);
        await AddInstanceAsync(typeId, x: _DEPOSIT_X + 1);
        await AddInstanceAsync(typeId, x: 0, y: 0);

        await DiscoverForRoundAsync(_ROUND, OwnUnitOnDeposit());
        await DiscoverForRoundAsync(_ROUND + 1, SightTestData.Unit(_UNIT_ID, _PLAYER_ID, x: 0, y: 0, sightRange: 1));

        int?[] firstPass = [DepositTileId, _grid.IdOf(_DEPOSIT_X + 1, _DEPOSIT_Y)];
        int?[] expected = isFoundOnSight ? firstPass : [.. firstPass, _grid.IdOf(0, 0)];
        List<PlayerNotification> announced = await ReadAnnouncedAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(announced.Select(row => row.CampaignMapTileId), Is.EquivalentTo(expected));
            Assert.That(announced.Select(row => row.SubjectId), Is.All.EqualTo(typeId));
        }
    }

    [Test, Description("A find at the start of a Round belongs to the digest of the Round that just closed, and a find on a step to the Round it was made in.")]
    public async Task ShouldStampAFindForTheTurnThatReadsItAsync([Values] bool isOnStep)
    {
        await AddInstanceAsync(await AddTypeAsync(isFoundOnSight: true));

        await (isOnStep ? DiscoverOnStepAsync(OwnUnitOnDeposit()) : DiscoverForRoundAsync(_ROUND, OwnUnitOnDeposit()));

        Assert.That((await ReadAnnouncedAsync()).Single().RoundNumber, Is.EqualTo(isOnStep ? _ROUND : _ROUND - 1));
    }

    [Test, Description("A deposit found again a layer down within the same digest is not announced twice, which the unique index would refuse.")]
    public async Task ShouldAnnounceATileOncePerDigestAsync()
    {
        int typeId = await AddTypeAsync(isFoundOnSight: false, likelihood: 0, layers: 3);
        int instanceId = await AddInstanceAsync(typeId, quantity: null, layerQuantities: [0, 1_000, 1_000]);

        await DiscoverOnStepAsync(OwnUnitOnDeposit());
        await WorkOutLayerAsync(instanceId, layerNumber: 2);
        await DiscoverForRoundAsync(_ROUND + 1, OwnUnitOnDeposit());

        using (Assert.EnterMultipleScope())
        {
            Assert.That((await ReadKnownAsync()).Single().DeepestLayerSurveyed, Is.EqualTo(3));
            Assert.That(await ReadAnnouncedAsync(), Has.Count.EqualTo(1));
        }
    }

    private int DepositTileId => _grid.IdOf(_DEPOSIT_X, _DEPOSIT_Y);

    private static SightObserver OwnUnitOnDeposit()
    {
        return SightTestData.Unit(_UNIT_ID, _PLAYER_ID, _DEPOSIT_X, _DEPOSIT_Y, sightRange: 1);
    }

    private async Task DiscoverForRoundAsync(int roundNumber, params SightObserver[] observers)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        await _service.DiscoverForRoundAsync(context, _GAME_ID, roundNumber, SightTestData.ViewsOf(_grid, observers));
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// The pass a step of the Player's Unit makes in <see cref="_ROUND"/>.
    /// </summary>
    private async Task DiscoverOnStepAsync(params SightObserver[] observers)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        await _service.DiscoverOnStepAsync(context, _GAME_ID, _PLAYER_ID, _ROUND, [_UNIT_ID], SightTestData.ViewsOf(_grid, observers));
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Searches over enough Rounds that only an impossible find is missed, and returns how many instances were found.
    /// </summary>
    private async Task<int> DiscoverManyRoundsAsync()
    {
        for (int round = _ROUND; round < _ROUND + 30; round++)
        {
            await DiscoverForRoundAsync(round, OwnUnitOnDeposit());
        }

        return (await ReadKnownAsync()).Count;
    }

    /// <summary>
    /// Adds a modifier of half the scale off the Likelihood for each target given.
    /// </summary>
    private async Task AddLikelihoodModifiersAsync(params (int PlayerId, int? TypeId, int? CategoryId)[] targets)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerMapResourceModifiers.AddRange(targets.Select(target => new PlayerMapResourceModifier
        {
            GameId = _GAME_ID,
            PlayerId = target.PlayerId,
            SourceType = ModifierSourceType.Technology,
            SourceId = 1,
            MapResourceTypeId = target.TypeId,
            MapResourceCategoryId = target.CategoryId,
            Target = MapResourceModifierTarget.DiscoveryLikelihood,
            FlatValue = -500
        }));

        await context.SaveChangesAsync();
    }

    private async Task WorkOutLayerAsync(int instanceId, int layerNumber)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        (await context.MapResourceInstanceLayers.SingleAsync(layer => layer.MapResourceInstanceId == instanceId && layer.LayerNumber == layerNumber)).Quantity = 0;
        await context.SaveChangesAsync();
    }

    private async Task<List<PlayerNotification>> ReadAnnouncedAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.PlayerNotifications.Where(row => row.NotificationType == PlayerNotificationType.MapResourceFound).ToListAsync();
    }

    private async Task<List<PlayerKnownMapResource>> ReadKnownAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.PlayerKnownMapResources.ToListAsync();
    }

    /// <param name="layers">How many layers a stratified type has, every deeper one certain to be found, or 0 for a type without layers.</param>
    private async Task<int> AddTypeAsync(bool isFoundOnSight, int likelihood = 0, bool isLocked = false, int layers = 0, bool isSecondLayerLocked = false)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var type = new MapResourceType
        {
            Code = "TestType",
            DisplayName = "Test Type",
            MapResourceCategoryId = _CATEGORY_ID,
            IsFoundOnSight = isFoundOnSight,
            IsLockedUntilTechnology = isLocked,
            DiscoveryLikelihood = likelihood,
            IsStratified = layers > 0,
            Layers = [.. Enumerable.Range(1, layers).Select(number => new MapResourceTypeLayer
            {
                LayerNumber = number,
                AssetId = 1,
                DiscoveryLikelihood = number == 1 ? null : 1,
                IsLockedUntilTechnology = isSecondLayerLocked && number == 2
            })]
        };

        context.MapResourceTypes.Add(type);
        await context.SaveChangesAsync();

        return type.Id;
    }

    private async Task<int> AddInstanceAsync(int typeId, int x = _DEPOSIT_X, int y = _DEPOSIT_Y, long? quantity = 1_000, long[]? layerQuantities = null)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var instance = new MapResourceInstance { GameId = _GAME_ID, CampaignMapId = _grid.IdOf(x, y), MapResourceTypeId = typeId, Slot = 1, Quantity = quantity };
        context.MapResourceInstances.Add(instance);
        await context.SaveChangesAsync();

        context.MapResourceInstanceLayers.AddRange((layerQuantities ?? []).Select((amount, index) => new MapResourceInstanceLayer
        {
            GameId = _GAME_ID,
            MapResourceInstanceId = instance.Id,
            LayerNumber = index + 1,
            AssetId = amount == 0 ? null : 1,
            Quantity = amount
        }));

        await context.SaveChangesAsync();

        return instance.Id;
    }

    /// <summary>
    /// A finished Settlement of the Player's that owns the deposit's tile, with that tile in its expansion order.
    /// </summary>
    private async Task AddSettlementAsync(int x, int y, SettlementExpansionStatus workedStatus)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var settlement = new Settlement
        {
            GameId = _GAME_ID,
            FoundingPlayerId = _PLAYER_ID,
            StructureInstance = new StructureInstance { GameId = _GAME_ID, CampaignMapTileId = _grid.IdOf(x, y), OwnedByPlayerId = _PLAYER_ID, CompletedOnTurnId = 1 }
        };

        context.Settlements.Add(settlement);
        await context.SaveChangesAsync();

        context.CampaignMaps.Add(new CampaignMap
        {
            CampaignMapId = DepositTileId,
            GameId = _GAME_ID,
            XCoord = _DEPOSIT_X,
            YCoord = _DEPOSIT_Y,
            BiomeTypeId = BiomeType.Grassland,
            CampaignMapGeographyTypeId = CampaignMapGeographyType.Flat,
            Biome = null!,
            Geography = null!,
            Game = null!,
            FirstVisitor = null,
            LastVisitor = null,
            OwnedBy = null,
            OwnedBySettlementId = settlement.Id
        });

        context.SettlementExpansionTiles.Add(new SettlementExpansionTile { SettlementId = settlement.Id, CampaignMapId = DepositTileId, ExpansionOrder = 2, Status = workedStatus });
        await context.SaveChangesAsync();
    }
}
