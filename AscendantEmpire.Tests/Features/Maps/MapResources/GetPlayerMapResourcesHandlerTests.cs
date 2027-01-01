using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Maps.MapResources.Handlers;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.BackendContracts.MapResources.GetPlayerMapResources;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Maps.MapResources;
using AscendantEmpire.Domain.Entities.Technologies;
using AscendantEmpire.Domain.Enums;
using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Technologies;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Maps.MapResources;

/// <summary>
/// Tests for <see cref="GetPlayerMapResourcesHandler"/>: that a Player is told about the MapResources they have discovered and can see, and nothing else.
/// </summary>
/// <remarks>
/// <para>
/// On the in-memory tier. The handler's own reads are LINQ only; sight and geometry are substituted, because the sight rules have their own tests and all
/// this handler does with them is ask whether a tile is in view. The estimate comes from the real <see cref="MapResourceEstimationRules"/>, so the number
/// the client would receive is the one asserted on.
/// </para>
/// <para>
/// The map is 10 x 10 with its block of tile ids starting at 1, so a tile's id is <c>1 + (y * 10) + x</c>. By default the Player sees only (3, 4).
/// </para>
/// </remarks>
[TestFixture]
internal sealed class GetPlayerMapResourcesHandlerTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 2;
    private const int _OTHER_PLAYER_ID = 3;

    private const long _GAME_SEED = 20261108;

    private const int _MAP_WIDTH = 10;
    private const int _OFFSET = 1;

    private const int _SEEN_X = 3;
    private const int _SEEN_Y = 4;

    /// <summary>A second tile the Player sees, for the cases that need one type or Asset to turn up on two tiles at once.</summary>
    private const int _SECOND_SEEN_X = 5;
    private const int _SECOND_SEEN_Y = 6;

    private const int _UNSEEN_X = 8;
    private const int _UNSEEN_Y = 9;

    /// <summary>The turn a tile the Player has explored was first seen on. Any value will do: it is the presence of one that marks the tile explored.</summary>
    private const int _FIRST_SEEN_TURN_ID = 1;

    /// <summary>How many ids each Player's tile rows are given, so two Players' rows for one tile cannot collide on the hand-assigned key.</summary>
    private const int _PLAYER_TILE_ID_RANGE = 1_000;

    private const long _TRUE_QUANTITY = 1_000_000;
    private const decimal _FUZZY_FACTOR = 0.100m;

    /// <summary>A Distribution's larger Asset amount, scaled: 200 units of oak.</summary>
    private const long _OAK_AMOUNT = 200_000;

    /// <summary>A Distribution's smaller Asset amount, scaled: 50 units of cedar. Kept well clear of a unit so no estimate of it rounds away.</summary>
    private const long _CEDAR_AMOUNT = 50_000;

    private ISightDataReader _sightDataReader = null!;
    private IFieldOfViewService _fieldOfViewService = null!;
    private GetPlayerMapResourcesHandler _handler = null!;

    private int _berryTypeId;
    private int _coalTypeId;
    private int _timberTypeId;

    private int _oakAssetId;
    private int _cedarAssetId;

    [SetUp]
    public async Task SetUpHandlerAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.GameIndex.Add(new GameIndex
            {
                Id = _GAME_ID,
                CampaignMapIndexId = 1,
                GameName = "Resource Read Game",
                NumberOfPlayers = 2,
                CreationStatus = GameCreationStatus.SetupComplete,
                PlayStatus = GamePlayStatus.InProgress,
                CreatedAt = DateTimeOffset.UtcNow,
                GenerationSeed = _GAME_SEED,
                BattleMapSize = 50
            });

            var berry = new MapResourceType
            {
                Code = "TestBerry",
                DisplayName = "Test Berry",
                MapResourceCategoryId = 1,
                IconPath = "/resources/food/berries_40px.png",
                IsFoundOnSight = true,
                DiscoveryLikelihood = 1m
            };

            var coal = new MapResourceType
            {
                Code = "TestCoal",
                DisplayName = "Test Coal",
                MapResourceCategoryId = 1,
                IsStratified = true,
                IsFoundOnSight = true,
                DiscoveryLikelihood = 1m
            };

            // No icon: a forest's wood is already said by its Biome, which is the case that makes the toolbar fall back to naming the type.
            var timber = new MapResourceType
            {
                Code = "TestTimber",
                DisplayName = "Test Timber",
                MapResourceCategoryId = 1,
                IsRenewable = true,
                IsDistribution = true,
                IsFoundOnSight = true,
                DiscoveryLikelihood = 1m
            };

            context.MapResourceTypes.AddRange(berry, coal, timber);
            await context.SaveChangesAsync();

            _berryTypeId = berry.Id;
            _coalTypeId = coal.Id;
            _timberTypeId = timber.Id;

            _oakAssetId = await AddAssetAsync(context, "Wood.Oak", "Test Oak", "/assets/wood/oak_40px.png");
            _cedarAssetId = await AddAssetAsync(context, "Wood.Cedar", "Test Cedar", "/assets/wood/cedar_40px.png");
        }

        _sightDataReader = Substitute.For<ISightDataReader>();
        _sightDataReader
            .GetGeometryAsync(Arg.Any<AscendantEmpireContext>(), _GAME_ID, Arg.Any<CancellationToken>())
            .Returns(new CampaignMapGeometry(CampaignMapOffsetId: _OFFSET, Width: _MAP_WIDTH, Height: 10, WrapsHorizontally: false, WrapsVertically: false));

        _fieldOfViewService = Substitute.For<IFieldOfViewService>();
        SetSeenTiles(BuildSeenTile(_SEEN_X, _SEEN_Y));

        _handler = new GetPlayerMapResourcesHandler(
            NullLogger<GetPlayerMapResourcesHandler>.Instance,
            DbFactory,
            _sightDataReader,
            _fieldOfViewService);
    }

    #region What the Player is told about

    [Test, Description("A discovered resource on a tile in live sight is reported, so a berry patch the Player knows of shows on the tile they are watching.")]
    public async Task ShouldReturnADiscoveredResourceOnASeenTileAsync()
    {
        await PlaceAndDiscoverAsync(_berryTypeId, _SEEN_X, _SEEN_Y, _PLAYER_ID);

        ServiceResult<PlayerMapResources> result = await HandleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));
            Assert.That(result.SuccessValue!.Resources, Has.Count.EqualTo(1));
            Assert.That(result.SuccessValue.Resources.Single().X, Is.EqualTo(_SEEN_X));
            Assert.That(result.SuccessValue.Resources.Single().Y, Is.EqualTo(_SEEN_Y));
        }
    }

    [Test, Description("A resource the Player has seen is still reported once they look away, because what they last saw stays on their map.")]
    public async Task ShouldStillReportASeenResourceOnAnUnwatchedTileAsync()
    {
        await PlaceAndDiscoverAsync(_berryTypeId, _UNSEEN_X, _UNSEEN_Y, _PLAYER_ID);
        await SeeThenLookAwayAsync();

        ServiceResult<PlayerMapResources> result = await HandleAsync();

        PlayerMapResourceEntry entry = result.SuccessValue!.Resources.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(entry.X, Is.EqualTo(_UNSEEN_X), "An unwatched tile is placed from the map's geometry rather than from what is seen.");
            Assert.That(entry.Y, Is.EqualTo(_UNSEEN_Y));
            Assert.That(entry.IsObserved, Is.False);
        }
    }

    [Test, Description("An unwatched resource comes with no quantity, since a quantity moves as others extract it and would leak what they have been doing.")]
    public async Task ShouldReportNoQuantityForAnUnwatchedResourceAsync()
    {
        await PlaceAndDiscoverAsync(_berryTypeId, _UNSEEN_X, _UNSEEN_Y, _PLAYER_ID);
        await SeeThenLookAwayAsync();

        ServiceResult<PlayerMapResources> result = await HandleAsync();

        Assert.That(result.SuccessValue!.Resources.Single().EstimatedQuantity, Is.Null);
    }

    [Test, Description("A resource on a tile in live sight is marked observed, which is what tells the tile it may draw a quantity.")]
    public async Task ShouldMarkAResourceOnASeenTileAsObservedAsync()
    {
        await PlaceAndDiscoverAsync(_berryTypeId, _SEEN_X, _SEEN_Y, _PLAYER_ID);

        ServiceResult<PlayerMapResources> result = await HandleAsync();

        Assert.That(result.SuccessValue!.Resources.Single().IsObserved, Is.True);
    }

    [Test, Description("A Player whose Observers can see nothing still gets what they remember, just without quantities.")]
    public async Task ShouldReportWhatIsRememberedWhenThePlayerSeesNothingAsync()
    {
        await PlaceAndDiscoverAsync(_berryTypeId, _SEEN_X, _SEEN_Y, _PLAYER_ID);
        await HandleAsync();
        SetSeenTiles();

        ServiceResult<PlayerMapResources> result = await HandleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.SuccessValue!.Resources, Has.Count.EqualTo(1));
            Assert.That(result.SuccessValue.Resources.Single().IsObserved, Is.False);
        }
    }

    [Test, Description("An undiscovered resource on a seen tile is left out, so standing next to uranium does not reveal it.")]
    public async Task ShouldOmitAResourceThePlayerHasNotDiscoveredAsync()
    {
        await PlaceInstanceAsync(_berryTypeId, _SEEN_X, _SEEN_Y);

        ServiceResult<PlayerMapResources> result = await HandleAsync();

        Assert.That(result.SuccessValue!.Resources, Is.Empty);
    }

    [Test, Description("A discovery on ground the Player has never been to is withheld, so a new Game does not hand them the whole map's resources.")]
    public async Task ShouldOmitADiscoveryOnAnUnexploredTileAsync()
    {
        await PlaceAndDiscoverAsync(_berryTypeId, _UNSEEN_X, _UNSEEN_Y, _PLAYER_ID, isExplored: false);

        ServiceResult<PlayerMapResources> result = await HandleAsync();

        Assert.That(result.SuccessValue!.Resources, Is.Empty);
    }

    [Test, Description("A tile in sight counts as seen before the explored stamp is written, so a patch beside a start position shows on the Game's first turn.")]
    public async Task ShouldReportADiscoveryOnAnUnstampedTileInSightAsync()
    {
        // What a new Game looks like on its first read: the start tile is in plain sight, and FirstSeenOnTurnId is written by the map read, not by setup.
        await PlaceAndDiscoverAsync(_berryTypeId, _SEEN_X, _SEEN_Y, _PLAYER_ID, isExplored: false);

        ServiceResult<PlayerMapResources> result = await HandleAsync();

        PlayerMapResourceEntry entry = result.SuccessValue!.Resources.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(entry.IsObserved, Is.True);
            Assert.That(entry.EstimatedQuantity, Is.Not.Null, "A tile in sight carries an estimate, stamp or no stamp.");
        }
    }

    [Test, Description("A patch that spread onto explored ground out of sight is withheld until the Player looks, since nothing of theirs saw it arrive.")]
    public async Task ShouldOmitADiscoveryNotYetSeenOnExploredGroundAsync()
    {
        await PlaceAndDiscoverAsync(_berryTypeId, _UNSEEN_X, _UNSEEN_Y, _PLAYER_ID);

        ServiceResult<PlayerMapResources> result = await HandleAsync();

        Assert.That(result.SuccessValue!.Resources, Is.Empty);
    }

    [Test, Description("What a Player remembers is withheld once their map is hidden, so ground returned to fog discloses nothing.")]
    public async Task ShouldOmitARememberedResourceWhenTheTileIsNoLongerExploredAsync()
    {
        await PlaceAndDiscoverAsync(_berryTypeId, _UNSEEN_X, _UNSEEN_Y, _PLAYER_ID, isExplored: false);
        await SeeThenLookAwayAsync();

        ServiceResult<PlayerMapResources> result = await HandleAsync();

        Assert.That(result.SuccessValue!.Resources, Is.Empty);
    }

    [Test, Description("A patch emptied in sight leaves the map at once and stays gone when the Player looks away, so a dormant patch never lingers as an icon.")]
    public async Task ShouldForgetAResourceExhaustedInSightAsync()
    {
        int instanceId = await PlaceAndDiscoverAsync(_berryTypeId, _SEEN_X, _SEEN_Y, _PLAYER_ID);
        await HandleAsync();
        await SetQuantityAsync(instanceId, 0);

        ServiceResult<PlayerMapResources> inSight = await HandleAsync();
        SetSeenTiles();
        ServiceResult<PlayerMapResources> outOfSight = await HandleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(inSight.SuccessValue!.Resources, Is.Empty);
            Assert.That(inSight.SuccessValue.Types, Is.Empty);
            Assert.That(outOfSight.SuccessValue!.Resources, Is.Empty);
        }
    }

    [Test, Description("A patch emptied out of sight stays on the map until the Player looks again, so it does not leak what others have been doing there.")]
    public async Task ShouldKeepAResourceExhaustedOutOfSightUntilItIsSeenAsync()
    {
        int instanceId = await PlaceAndDiscoverAsync(_berryTypeId, _UNSEEN_X, _UNSEEN_Y, _PLAYER_ID);
        await SeeThenLookAwayAsync();
        await SetQuantityAsync(instanceId, 0);

        ServiceResult<PlayerMapResources> outOfSight = await HandleAsync();
        SetSeenTiles(BuildSeenTile(_UNSEEN_X, _UNSEEN_Y));
        ServiceResult<PlayerMapResources> inSight = await HandleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(outOfSight.SuccessValue!.Resources, Has.Count.EqualTo(1));
            Assert.That(inSight.SuccessValue!.Resources, Is.Empty);
        }
    }

    [Test, Description("A patch that regrows out of sight stays off the map until the Player looks again, so its return is only learned by seeing it.")]
    public async Task ShouldKeepARegrownResourceHiddenUntilItIsSeenAsync()
    {
        int instanceId = await PlaceAndDiscoverAsync(_berryTypeId, _UNSEEN_X, _UNSEEN_Y, _PLAYER_ID, quantity: 0);
        await SeeThenLookAwayAsync();
        await SetQuantityAsync(instanceId, _TRUE_QUANTITY);

        ServiceResult<PlayerMapResources> outOfSight = await HandleAsync();
        SetSeenTiles(BuildSeenTile(_UNSEEN_X, _UNSEEN_Y));
        ServiceResult<PlayerMapResources> inSight = await HandleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(outOfSight.SuccessValue!.Resources, Is.Empty);
            Assert.That(inSight.SuccessValue!.Resources, Has.Count.EqualTo(1));
        }
    }

    [Test, Description("A patch deleted for good out of sight stays on the map until the Player looks again, though its instance and discovery are gone.")]
    public async Task ShouldKeepADeletedResourceUntilItsTileIsSeenAsync()
    {
        int instanceId = await PlaceAndDiscoverAsync(_berryTypeId, _UNSEEN_X, _UNSEEN_Y, _PLAYER_ID);
        await SeeThenLookAwayAsync();
        await DeleteInstanceAsync(instanceId);

        ServiceResult<PlayerMapResources> outOfSight = await HandleAsync();
        SetSeenTiles(BuildSeenTile(_UNSEEN_X, _UNSEEN_Y));
        ServiceResult<PlayerMapResources> inSight = await HandleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(outOfSight.SuccessValue!.Resources, Has.Count.EqualTo(1));
            Assert.That(outOfSight.SuccessValue.Types.Select(type => type.Id), Is.EqualTo(new[] { _berryTypeId }), "A remembered entry still needs its name and icon.");
            Assert.That(inSight.SuccessValue!.Resources, Is.Empty);
        }
    }

    [Test, Description("A slot that changed hands out of sight shows its new type once seen and remembers that one, rather than clashing with the old memory.")]
    public async Task ShouldRememberTheNewTypeWhenASlotChangesHandsAsync()
    {
        int berryId = await PlaceAndDiscoverAsync(_berryTypeId, _UNSEEN_X, _UNSEEN_Y, _PLAYER_ID);
        await SeeThenLookAwayAsync();
        await DeleteInstanceAsync(berryId);
        await PlaceAndDiscoverAsync(_coalTypeId, _UNSEEN_X, _UNSEEN_Y, _PLAYER_ID, quantity: null, addPlayerTile: false);
        await SeeThenLookAwayAsync();

        ServiceResult<PlayerMapResources> result = await HandleAsync();

        Assert.That(result.SuccessValue!.Resources.Select(entry => entry.MapResourceTypeId), Is.EqualTo(new[] { _coalTypeId }));
    }

    [Test, Description("A type locked after the Player discovered it leaves their map, whether they are watching the tile or only remember it.")]
    public async Task ShouldHideADiscoveredTypeWhenItIsLockedAsync([Values] bool isInSight)
    {
        await PlaceAndDiscoverAsync(_berryTypeId, _UNSEEN_X, _UNSEEN_Y, _PLAYER_ID);
        await SeeThenLookAwayAsync();
        await LockTypeAsync(_berryTypeId);

        if (isInSight)
        {
            SetSeenTiles(BuildSeenTile(_UNSEEN_X, _UNSEEN_Y));
        }

        ServiceResult<PlayerMapResources> result = await HandleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.SuccessValue!.Resources, Is.Empty);
            Assert.That(result.SuccessValue.Types, Is.Empty);
        }
    }

    [Test, Description("Another Player's discovery is not the caller's, so one Player finding a seam tells the others nothing.")]
    public async Task ShouldOmitAnotherPlayersDiscoveryAsync()
    {
        await PlaceAndDiscoverAsync(_berryTypeId, _SEEN_X, _SEEN_Y, _OTHER_PLAYER_ID);

        // The caller has explored the tile themselves, so it is the missing discovery that withholds the resource and not the missing exploration.
        await AddPlayerTileAsync(_SEEN_X, _SEEN_Y, _PLAYER_ID, isExplored: true);

        ServiceResult<PlayerMapResources> result = await HandleAsync();

        Assert.That(result.SuccessValue!.Resources, Is.Empty);
    }
    #endregion

    #region What each entry carries

    [Test, Description("An entry carries the type's code, name and icon, so the tile can draw it without a second request.")]
    public async Task ShouldDescribeTheResourceSoTheTileCanDrawItAsync()
    {
        await PlaceAndDiscoverAsync(_berryTypeId, _SEEN_X, _SEEN_Y, _PLAYER_ID);

        ServiceResult<PlayerMapResources> result = await HandleAsync();

        PlayerMapResourceType type = result.SuccessValue!.Types.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.SuccessValue!.Resources.Single().MapResourceTypeId, Is.EqualTo(_berryTypeId), "An entry names its type by id and nothing more.");
            Assert.That(type.Id, Is.EqualTo(_berryTypeId));
            Assert.That(type.Code, Is.EqualTo("TestBerry"));
            Assert.That(type.DisplayName, Is.EqualTo("Test Berry"));
            Assert.That(type.IconPath, Is.EqualTo("/resources/food/berries_40px.png"));
        }
    }

    [Test, Description("A type on many tiles is described once, so a map of forest does not repeat one type's name and icon per tile.")]
    public async Task ShouldDescribeATypeOnceHoweverManyTilesHoldItAsync()
    {
        await PlaceAndDiscoverAsync(_berryTypeId, _SEEN_X, _SEEN_Y, _PLAYER_ID);
        await PlaceAndDiscoverAsync(_berryTypeId, _UNSEEN_X, _UNSEEN_Y, _PLAYER_ID);
        await SeeThenLookAwayAsync();

        ServiceResult<PlayerMapResources> result = await HandleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.SuccessValue!.Resources, Has.Exactly(2).Items);
            Assert.That(result.SuccessValue!.Types.Select(type => type.Id), Is.EqualTo(new[] { _berryTypeId }));
        }
    }

    [Test, Description("Only the types the Player is actually told about are described, so the lookup cannot disclose a type they have discovered nothing of.")]
    public async Task ShouldDescribeOnlyTheTypesReportedAsync()
    {
        await PlaceAndDiscoverAsync(_berryTypeId, _SEEN_X, _SEEN_Y, _PLAYER_ID);

        ServiceResult<PlayerMapResources> result = await HandleAsync();

        Assert.That(result.SuccessValue!.Types.Select(type => type.Code), Is.EqualTo(new[] { "TestBerry" }));
    }

    [Test, Description("A visible type names the technology that would let the Player use it, and stops once they have it.")]
    public async Task ShouldNameTheTechnologyATypeIsWaitingForAsync([Values] bool requiresResearch, [Values] bool isResearched)
    {
        const string TECHNOLOGY_NAME = "Test Technology";

        await PlaceAndDiscoverAsync(_berryTypeId, _SEEN_X, _SEEN_Y, _PLAYER_ID);

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            MapResourceType berry = await context.MapResourceTypes.SingleAsync(type => type.Id == _berryTypeId);
            berry.RequiresResearchToExtract = requiresResearch;

            context.Technologies.Add(new Technology
            {
                Code = "TestTechnology",
                DisplayName = TECHNOLOGY_NAME,
                IconPath = string.Empty,
                Era = TechnologyEra.Stone,
                SortOrder = 1,
                Grants = [new TechnologyGrant { TargetType = TechnologyGrantTargetType.MapResourceType, TargetId = _berryTypeId, GrantEffect = TechnologyGrantEffect.Unlock }]
            });

            if (isResearched)
            {
                context.PlayerMapResourceTypeKnowledge.Add(new PlayerMapResourceTypeKnowledge { GameId = _GAME_ID, PlayerId = _PLAYER_ID, MapResourceTypeId = _berryTypeId, ResearchedOnRound = 1 });
            }

            await context.SaveChangesAsync();
        }

        ServiceResult<PlayerMapResources> result = await HandleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.SuccessValue!.Resources, Has.Count.EqualTo(1));
            Assert.That(result.SuccessValue.Types.Single().RequiredTechnologyName, Is.EqualTo(requiresResearch && !isResearched ? TECHNOLOGY_NAME : null));
        }
    }

    [Test, Description("The quantity reported is the Player's fuzzed estimate, never the instance's true quantity.")]
    public async Task ShouldReportAnEstimateRatherThanTheTrueQuantityAsync()
    {
        int instanceId = await PlaceAndDiscoverAsync(_berryTypeId, _SEEN_X, _SEEN_Y, _PLAYER_ID);

        ServiceResult<PlayerMapResources> result = await HandleAsync();

        long rawEstimate = MapResourceEstimationRules.Estimate(_GAME_SEED, instanceId, _PLAYER_ID, _TRUE_QUANTITY, _FUZZY_FACTOR)!.Value;

        Assert.That(result.SuccessValue!.Resources.Single().EstimatedQuantity, Is.EqualTo(ScaledAmount.FromRaw(rawEstimate).ToDecimal()));
    }

    [Test, Description("The estimate leaves in whole units, so no client has to know the scale the quantity is stored at.")]
    public async Task ShouldReportTheEstimateInWholeUnitsAsync()
    {
        await PlaceAndDiscoverAsync(_berryTypeId, _SEEN_X, _SEEN_Y, _PLAYER_ID);

        ServiceResult<PlayerMapResources> result = await HandleAsync();

        // Within the fuzzy factor of the true quantity descaled: a raw figure would be a thousand times larger than this range.
        decimal trueWhole = ScaledAmount.FromRaw(_TRUE_QUANTITY).ToDecimal();

        Assert.That(
            result.SuccessValue!.Resources.Single().EstimatedQuantity,
            Is.EqualTo(trueWhole).Within(trueWhole * _FUZZY_FACTOR));
    }

    [Test, Description("A stratified instance reports no quantity and no amounts, because its quantity lives in layers a Player has to survey.")]
    public async Task ShouldReportNoQuantityForAStratifiedInstanceAsync()
    {
        await PlaceAndDiscoverAsync(_coalTypeId, _SEEN_X, _SEEN_Y, _PLAYER_ID, quantity: null, fuzzyFactor: null);

        ServiceResult<PlayerMapResources> result = await HandleAsync();

        PlayerMapResourceEntry entry = result.SuccessValue!.Resources.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(entry.EstimatedQuantity, Is.Null);
            Assert.That(entry.AssetAmounts, Is.Empty);
        }
    }
    #endregion

    #region What a Distribution carries

    [Test, Description("A Distribution reports one entry per Asset it holds, so a forest tells the Player which woods are in it rather than only that it is wooded.")]
    public async Task ShouldReportAnEntryPerAssetWhenTheInstanceIsADistributionAsync()
    {
        int instanceId = await PlaceAndDiscoverAsync(_timberTypeId, _SEEN_X, _SEEN_Y, _PLAYER_ID, quantity: null);
        await AddAssetAmountAsync(instanceId, _oakAssetId, _OAK_AMOUNT);
        await AddAssetAmountAsync(instanceId, _cedarAssetId, _CEDAR_AMOUNT);

        ServiceResult<PlayerMapResources> result = await HandleAsync();

        PlayerMapResourceEntry entry = result.SuccessValue!.Resources.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(entry.AssetAmounts.Select(amount => amount.AssetId), Is.EquivalentTo(new[] { _oakAssetId, _cedarAssetId }));
            Assert.That(result.SuccessValue!.Assets.Select(asset => asset.DisplayName), Is.EquivalentTo(new[] { "Test Oak", "Test Cedar" }));
            Assert.That(result.SuccessValue!.Assets.Select(asset => asset.IconPath), Has.All.Not.Empty);
        }
    }

    [Test, Description("An Asset on many tiles is described once, so a forested map does not repeat one wood's name and icon per tile.")]
    public async Task ShouldDescribeAnAssetOnceHoweverManyTilesHoldItAsync()
    {
        int firstInstanceId = await PlaceAndDiscoverAsync(_timberTypeId, _SEEN_X, _SEEN_Y, _PLAYER_ID, quantity: null);
        await AddAssetAmountAsync(firstInstanceId, _oakAssetId, _OAK_AMOUNT);

        int secondInstanceId = await PlaceAndDiscoverAsync(_timberTypeId, _SECOND_SEEN_X, _SECOND_SEEN_Y, _PLAYER_ID, quantity: null);
        await AddAssetAmountAsync(secondInstanceId, _oakAssetId, _OAK_AMOUNT);

        SetSeenTiles(BuildSeenTile(_SEEN_X, _SEEN_Y), BuildSeenTile(_SECOND_SEEN_X, _SECOND_SEEN_Y));

        ServiceResult<PlayerMapResources> result = await HandleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.SuccessValue!.Resources.SelectMany(entry => entry.AssetAmounts), Has.Exactly(2).Items);
            Assert.That(result.SuccessValue!.Assets.Select(asset => asset.Id), Is.EqualTo(new[] { _oakAssetId }));
        }
    }

    [Test, Description("No Asset is described when none is reported, so a Player watching no Distribution is sent no Asset catalogue at all.")]
    public async Task ShouldDescribeNoAssetsWhenNoneAreReportedAsync()
    {
        await PlaceAndDiscoverAsync(_berryTypeId, _SEEN_X, _SEEN_Y, _PLAYER_ID);

        ServiceResult<PlayerMapResources> result = await HandleAsync();

        Assert.That(result.SuccessValue!.Assets, Is.Empty);
    }

    [Test, Description("An Asset at zero is left out, so a wood that has been felled out of a tile is not listed as still growing there.")]
    public async Task ShouldOmitAnAssetWithNoAmountLeftAsync()
    {
        int instanceId = await PlaceAndDiscoverAsync(_timberTypeId, _SEEN_X, _SEEN_Y, _PLAYER_ID, quantity: null);
        await AddAssetAmountAsync(instanceId, _oakAssetId, _OAK_AMOUNT);
        await AddAssetAmountAsync(instanceId, _cedarAssetId, 0);

        ServiceResult<PlayerMapResources> result = await HandleAsync();

        Assert.That(result.SuccessValue!.Resources.Single().AssetAmounts.Select(amount => amount.AssetId), Is.EqualTo(new[] { _oakAssetId }));
    }

    [Test, Description("A Distribution leaves out only the Asset that is obsolete.")]
    public async Task ShouldLeaveOutAnObsoleteAssetOfADistributionAsync()
    {
        int instanceId = await PlaceAndDiscoverAsync(_timberTypeId, _SEEN_X, _SEEN_Y, _PLAYER_ID, quantity: null);
        await AddAssetAmountAsync(instanceId, _oakAssetId, _OAK_AMOUNT);
        await AddAssetAmountAsync(instanceId, _cedarAssetId, _CEDAR_AMOUNT);

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            // A second scenario Asset, or the type's only Asset would be obsolete and the whole type would leave the map.
            context.MapResourceDistributionScenarios.Add(new MapResourceDistributionScenario
            {
                MapResourceTypeId = _timberTypeId,
                ScenarioNumber = 99,
                Amounts =
                [
                    new MapResourceDistributionScenarioAmount { AssetId = _oakAssetId, Amount = _OAK_AMOUNT },
                    new MapResourceDistributionScenarioAmount { AssetId = _cedarAssetId, Amount = _CEDAR_AMOUNT }
                ]
            });

            await ObsoleteAssetTestData.AddAsync(context, _GAME_ID, _PLAYER_ID, [_cedarAssetId]);
        }

        ServiceResult<PlayerMapResources> result = await HandleAsync();

        Assert.That(result.SuccessValue!.Resources.Single().AssetAmounts.Select(amount => amount.AssetId), Is.EqualTo(new[] { _oakAssetId }));
    }

    [Test, Description("A Distribution with every Asset at zero is exhausted, so a fully felled forest is no longer named as holding timber.")]
    public async Task ShouldOmitADistributionWithNoAssetLeftAsync()
    {
        int instanceId = await PlaceAndDiscoverAsync(_timberTypeId, _SEEN_X, _SEEN_Y, _PLAYER_ID, quantity: null);
        await AddAssetAmountAsync(instanceId, _oakAssetId, 0);
        await AddAssetAmountAsync(instanceId, _cedarAssetId, 0);

        ServiceResult<PlayerMapResources> result = await HandleAsync();

        Assert.That(result.SuccessValue!.Resources, Is.Empty);
    }

    [Test, Description("Every Asset in one Distribution is scaled by the same multiplier, so the shares the Player reads are the true shares even though the figures are not.")]
    public async Task ShouldScaleEveryAssetByOneMultiplierAsync()
    {
        int instanceId = await PlaceAndDiscoverAsync(_timberTypeId, _SEEN_X, _SEEN_Y, _PLAYER_ID, quantity: null);
        await AddAssetAmountAsync(instanceId, _oakAssetId, _OAK_AMOUNT);
        await AddAssetAmountAsync(instanceId, _cedarAssetId, _CEDAR_AMOUNT);

        ServiceResult<PlayerMapResources> result = await HandleAsync();

        IReadOnlyCollection<PlayerMapResourceAssetAmount> amounts = result.SuccessValue!.Resources.Single().AssetAmounts;

        decimal oak = amounts.Single(amount => amount.AssetId == _oakAssetId).EstimatedAmount;
        decimal cedar = amounts.Single(amount => amount.AssetId == _cedarAssetId).EstimatedAmount;

        // The true ratio, allowing for the thousandth of a unit each figure may be rounded by.
        Assert.That(oak / cedar, Is.EqualTo((decimal)_OAK_AMOUNT / _CEDAR_AMOUNT).Within(0.01m));
    }

    [Test, Description("A sub-unit amount is still reported with its fraction intact, because whether so small a figure is worth drawing is the client's decision.")]
    public async Task ShouldReportASubUnitAmountAsync()
    {
        int instanceId = await PlaceAndDiscoverAsync(_timberTypeId, _SEEN_X, _SEEN_Y, _PLAYER_ID, quantity: null);
        await AddAssetAmountAsync(instanceId, _oakAssetId, 400);

        ServiceResult<PlayerMapResources> result = await HandleAsync();

        decimal estimate = result.SuccessValue!.Resources.Single().AssetAmounts.Single().EstimatedAmount;

        Assert.That(estimate, Is.GreaterThan(0m).And.LessThan(1m));
    }

    [Test, Description("A Distribution outside live sight reports no amounts, since an amount moves as others fell the tile and would leak what they have been doing.")]
    public async Task ShouldReportNoAssetAmountsWhenTheTileIsNotObservedAsync()
    {
        int instanceId = await PlaceAndDiscoverAsync(_timberTypeId, _UNSEEN_X, _UNSEEN_Y, _PLAYER_ID, quantity: null);
        await AddAssetAmountAsync(instanceId, _oakAssetId, _OAK_AMOUNT);
        await SeeThenLookAwayAsync();

        ServiceResult<PlayerMapResources> result = await HandleAsync();

        Assert.That(result.SuccessValue!.Resources.Single().AssetAmounts, Is.Empty);
    }

    [Test, Description("A Distribution whose type was authored with no fuzzy range reports no amounts, rather than figures claiming the Player knows them exactly.")]
    public async Task ShouldReportNoAssetAmountsWhenTheTypeHasNoFuzzyRangeAsync()
    {
        int instanceId = await PlaceAndDiscoverAsync(_timberTypeId, _SEEN_X, _SEEN_Y, _PLAYER_ID, quantity: null, fuzzyFactor: null);
        await AddAssetAmountAsync(instanceId, _oakAssetId, _OAK_AMOUNT);

        ServiceResult<PlayerMapResources> result = await HandleAsync();

        Assert.That(result.SuccessValue!.Resources.Single().AssetAmounts, Is.Empty);
    }

    [Test, Description("A Distribution still reports no single quantity, because it has none: its amounts are per Asset and no total is stored.")]
    public async Task ShouldReportNoQuantityForADistributionAsync()
    {
        int instanceId = await PlaceAndDiscoverAsync(_timberTypeId, _SEEN_X, _SEEN_Y, _PLAYER_ID, quantity: null);
        await AddAssetAmountAsync(instanceId, _oakAssetId, _OAK_AMOUNT);

        ServiceResult<PlayerMapResources> result = await HandleAsync();

        Assert.That(result.SuccessValue!.Resources.Single().EstimatedQuantity, Is.Null);
    }
    #endregion

    #region Failures

    [Test, Description("A Game with no map is reported as not found rather than answered with an empty map.")]
    public async Task ShouldFailWhenTheGameIsNotFoundAsync()
    {
        _sightDataReader
            .GetGeometryAsync(Arg.Any<AscendantEmpireContext>(), _GAME_ID, Arg.Any<CancellationToken>())
            .Returns((CampaignMapGeometry?)null);

        ServiceResult<PlayerMapResources> result = await HandleAsync();

        Assert.That(result.HasSucceeded, Is.False);
    }
    #endregion

    #region Helpers

    private async Task<ServiceResult<PlayerMapResources>> HandleAsync()
    {
        return await _handler.Handle(new GetPlayerMapResourcesRequest(_GAME_ID, _PLAYER_ID), CancellationToken.None);
    }

    /// <summary>
    /// Reads the map once with the usually unseen tile in sight, then puts it out of sight again, leaving the Player's memory of it behind.
    /// </summary>
    private async Task SeeThenLookAwayAsync()
    {
        SetSeenTiles(BuildSeenTile(_UNSEEN_X, _UNSEEN_Y));
        await HandleAsync();
        SetSeenTiles(BuildSeenTile(_SEEN_X, _SEEN_Y));
    }

    private async Task SetQuantityAsync(int instanceId, long quantity)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        MapResourceInstance instance = await context.MapResourceInstances.SingleAsync(row => row.Id == instanceId);
        instance.Quantity = quantity;

        await context.SaveChangesAsync();
    }

    private async Task LockTypeAsync(int typeId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        MapResourceType type = await context.MapResourceTypes.SingleAsync(candidate => candidate.Id == typeId);
        type.IsLockedUntilTechnology = true;
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Removes an instance and every discovery of it, as the end of a Round does once it has died for good.
    /// </summary>
    private async Task DeleteInstanceAsync(int instanceId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerKnownMapResources.RemoveRange(context.PlayerKnownMapResources.Where(known => known.MapResourceInstanceId == instanceId));
        context.MapResourceInstances.RemoveRange(context.MapResourceInstances.Where(instance => instance.Id == instanceId));

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Adds an Asset to the catalogue, for a Distribution's amounts to name.
    /// </summary>
    /// <remarks>
    /// The meta-category and storage class are literal ids: the in-memory provider enforces no foreign keys, and nothing in this handler reads either column.
    /// </remarks>
    /// <returns>The Asset's id.</returns>
    private static async Task<int> AddAssetAsync(AscendantEmpireContext context, string code, string displayName, string iconPath)
    {
        var asset = new Asset
        {
            Code = code,
            DisplayName = displayName,
            IconPath = iconPath,
            IsGradedAsset = false,
            SortOrder = 1,
            AssetMetaCategoryId = 1,
            StorageClassId = 1
        };

        context.Assets.Add(asset);
        await context.SaveChangesAsync();

        return asset.Id;
    }

    /// <summary>
    /// Gives a Distribution instance its own amount of one Asset, as game setup copies the scenario's.
    /// </summary>
    private async Task AddAssetAmountAsync(int instanceId, int assetId, long amount)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.MapResourceInstanceAmounts.Add(new MapResourceInstanceAmount
        {
            MapResourceInstanceId = instanceId,
            AssetId = assetId,
            GameId = _GAME_ID,
            Amount = amount
        });

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Adds an instance on the tile, with the default single-quantity values unless told otherwise.
    /// </summary>
    /// <returns>The instance's id.</returns>
    private async Task<int> PlaceInstanceAsync(
        int mapResourceTypeId,
        int x,
        int y,
        long? quantity = _TRUE_QUANTITY,
        decimal? fuzzyFactor = _FUZZY_FACTOR)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var instance = new MapResourceInstance
        {
            GameId = _GAME_ID,
            CampaignMapId = _OFFSET + (y * _MAP_WIDTH) + x,
            MapResourceTypeId = mapResourceTypeId,
            Slot = 1,
            Quantity = quantity,
            EstimationFuzzyFactor = fuzzyFactor,
            CreatedOnRound = 0
        };

        context.MapResourceInstances.Add(instance);
        await context.SaveChangesAsync();

        return instance.Id;
    }

    /// <summary>
    /// Adds an instance on the tile, records that the Player knows of it, and — unless <paramref name="isExplored"/> says otherwise — that they have been to
    /// the tile.
    /// </summary>
    /// <remarks>
    /// Explored by default because that is the ordinary state of a tile a Player has found something on. Pass <see langword="false"/> for ground whose
    /// explored stamp was cleared, which leaves what the Player had discovered there.
    /// </remarks>
    /// <param name="addPlayerTile">False for a second instance on a tile that already has the Player's map row, whose key would clash.</param>
    /// <returns>The instance's id.</returns>
    private async Task<int> PlaceAndDiscoverAsync(
        int mapResourceTypeId,
        int x,
        int y,
        int playerId,
        long? quantity = _TRUE_QUANTITY,
        decimal? fuzzyFactor = _FUZZY_FACTOR,
        bool isExplored = true,
        bool addPlayerTile = true)
    {
        int instanceId = await PlaceInstanceAsync(mapResourceTypeId, x, y, quantity, fuzzyFactor);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerKnownMapResources.Add(new PlayerKnownMapResource
        {
            GameId = _GAME_ID,
            PlayerId = playerId,
            MapResourceInstanceId = instanceId,
            DiscoveredOnRound = 0
        });

        await context.SaveChangesAsync();

        if (addPlayerTile)
        {
            await AddPlayerTileAsync(x, y, playerId, isExplored);
        }

        return instanceId;
    }

    /// <summary>
    /// Adds the Player's own map row for the tile, either explored or never visited.
    /// </summary>
    /// <remarks>
    /// Navigations are left null: the in-memory provider enforces no foreign keys, and the handler reads only the scalar columns — the same shortcut the
    /// river tiles in <c>GetTileSustenanceHandlerTests</c> take.
    /// <para>
    /// The key is set by hand because <c>PlayerCampaignMapId</c> is <c>ValueGeneratedNever</c>: production reserves a range of ids per Player, and this
    /// stands in for that with one id per Player and tile.
    /// </para>
    /// </remarks>
    private async Task AddPlayerTileAsync(int x, int y, int playerId, bool isExplored)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int campaignMapId = _OFFSET + (y * _MAP_WIDTH) + x;

        context.PlayerCampaignMaps.Add(new PlayerCampaignMap
        {
            PlayerCampaignMapId = (playerId * _PLAYER_TILE_ID_RANGE) + campaignMapId,
            GameId = _GAME_ID,
            PlayerId = playerId,
            CampaignMapId = campaignMapId,
            XCoord = x,
            YCoord = y,
            BiomeTypeId = BiomeType.Grassland,
            CampaignMapGeographyTypeId = CampaignMapGeographyType.Flat,
            FirstSeenOnTurnId = isExplored ? _FIRST_SEEN_TURN_ID : null,
            CampaignMap = null!,
            Biome = null!,
            Geography = null!,
            Game = null!,
            Player = null!
        });

        await context.SaveChangesAsync();
    }

    private void SetSeenTiles(params SightTerrain[] seenTiles)
    {
        var observer = new SightObserver
        {
            Id = 1,
            RecordType = RecordType.Unit,
            PlayerId = _PLAYER_ID,
            Location = new Coord(_SEEN_X, _SEEN_Y),
            BaseSightRange = 0,
            Detection = 0
        };

        IReadOnlyCollection<ObserverFieldOfView> fieldsOfView = [new ObserverFieldOfView(observer, seenTiles)];

        _fieldOfViewService
            .GetPlayerFieldOfViewAsync(_GAME_ID, _PLAYER_ID, Arg.Any<CampaignMapGeometry>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<IReadOnlyCollection<ObserverFieldOfView>>.Succeed(fieldsOfView));
    }

    private static SightTerrain BuildSeenTile(int x, int y)
    {
        return new SightTerrain
        {
            CampaignMapId = _OFFSET + (y * _MAP_WIDTH) + x,
            X = x,
            Y = y,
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
    #endregion
}
