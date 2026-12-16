using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Maps.TileAssets.Handlers;
using AscendantEmpire.Application.Features.Maps.TileAssets.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.BackendContracts.TileAssets.GetPlayerTileAssets;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Enums;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Maps.TileAssets.Handlers;

/// <summary>
/// Tests for <see cref="GetPlayerTileAssetsHandler"/>: a Player is shown the piles on the tiles they watch, and remembers the last they saw everywhere else.
/// </summary>
/// <remarks>
/// On the in-memory tier: the handler's reads and its memory rewrite are plain LINQ and tracked changes, and sight and geometry are substituted as in
/// <c>GetPlayerMapResourcesHandlerTests</c>. The map is 10 x 10 with tile ids starting at 1, so a tile's id is <c>1 + (y * 10) + x</c>. The Player sees only (3, 4).
/// </remarks>
[TestFixture]
internal sealed class GetPlayerTileAssetsHandlerTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 2;
    private const int _OTHER_PLAYER_ID = 3;

    private const int _MAP_WIDTH = 10;
    private const int _OFFSET = 1;

    private const int _SEEN_X = 3;
    private const int _SEEN_Y = 4;

    private const int _UNSEEN_X = 8;
    private const int _UNSEEN_Y = 9;

    private ISightDataReader _sightDataReader = null!;
    private IFieldOfViewService _fieldOfViewService = null!;
    private GetPlayerTileAssetsHandler _handler = null!;

    private int _woodAssetId;

    private static int SeenTileId => TileId(_SEEN_X, _SEEN_Y);

    private static int UnseenTileId => TileId(_UNSEEN_X, _UNSEEN_Y);

    [SetUp]
    public async Task SetUpHandlerAsync()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            var wood = new Asset
            {
                Code = "Wood.Oak",
                DisplayName = "Oak",
                IconPath = "/assets/wood/oak_40px.png",
                IsGradedAsset = false,
                SortOrder = 1,
                AssetMetaCategoryId = 1,
                StorageClassId = 1
            };

            context.Assets.Add(wood);
            await context.SaveChangesAsync();

            _woodAssetId = wood.Id;
        }

        _sightDataReader = Substitute.For<ISightDataReader>();
        _sightDataReader
            .GetGeometryAsync(Arg.Any<AscendantEmpireContext>(), _GAME_ID, Arg.Any<CancellationToken>())
            .Returns(new CampaignMapGeometry(CampaignMapOffsetId: _OFFSET, Width: _MAP_WIDTH, Height: 10, WrapsHorizontally: false, WrapsVertically: false));

        _fieldOfViewService = Substitute.For<IFieldOfViewService>();
        SetSeenTiles(BuildSeenTile(_SEEN_X, _SEEN_Y));

        _handler = new GetPlayerTileAssetsHandler(
            NullLogger<GetPlayerTileAssetsHandler>.Instance,
            DbFactory,
            _sightDataReader,
            _fieldOfViewService,
            new TileAssetReader());
    }

    [Test, Description("A pile on a watched tile is shown as it really is, and the sight is remembered so it is still on the map once the Player looks away.")]
    public async Task ShouldReturnAWatchedPileAndRememberItAsync()
    {
        await AddPileAsync(SeenTileId, quantityWhole: 20);

        ServiceResult<PlayerTileAssets> result = await HandleAsync();

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        PlayerTileAssetEntry pile = result.SuccessValue!.Piles.Single();
        PlayerKnownTileAsset memory = await context.PlayerKnownTileAssets.SingleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(pile.X, Is.EqualTo(_SEEN_X));
            Assert.That(pile.Y, Is.EqualTo(_SEEN_Y));
            Assert.That(pile.AssetId, Is.EqualTo(_woodAssetId));
            Assert.That(pile.Quantity, Is.EqualTo(20));
            Assert.That(pile.IsObserved, Is.True);
            Assert.That(result.SuccessValue.Assets.Single().DisplayName, Is.EqualTo("Oak"));
            Assert.That(result.SuccessValue.Assets.Single().IconPath, Is.EqualTo("/assets/wood/oak_40px.png"));
            Assert.That(memory.PlayerId, Is.EqualTo(_PLAYER_ID));
            Assert.That(memory.CampaignMapId, Is.EqualTo(SeenTileId));
            Assert.That(memory.Quantity, Is.EqualTo(Raw(20)));
        }
    }

    [Test, Description("A remembered pile still in sight is updated in place rather than deleted and re-added, so two reads at once never fight over the same row.")]
    public async Task ShouldUpdateAWatchedPilesMemoryInPlaceAsync()
    {
        await AddPileAsync(SeenTileId, quantityWhole: 20);
        await AddMemoryAsync(_PLAYER_ID, SeenTileId, quantityWhole: 10);

        int rememberedId;

        await using (AscendantEmpireContext before = await DbFactory.CreateDbContextAsync())
        {
            rememberedId = (await before.PlayerKnownTileAssets.SingleAsync()).Id;
        }

        await HandleAsync();

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        PlayerKnownTileAsset memory = await context.PlayerKnownTileAssets.SingleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(memory.Id, Is.EqualTo(rememberedId));
            Assert.That(memory.Quantity, Is.EqualTo(Raw(20)));
        }
    }

    [Test, Description("A tile out of sight shows what the Player last saw there, not what is there now, since the pile may have grown or gone without their knowing.")]
    public async Task ShouldReturnTheRememberedPileForATileOutOfSightAsync()
    {
        await AddPileAsync(UnseenTileId, quantityWhole: 20);
        await AddMemoryAsync(_PLAYER_ID, UnseenTileId, quantityWhole: 10);

        ServiceResult<PlayerTileAssets> result = await HandleAsync();

        PlayerTileAssetEntry pile = result.SuccessValue!.Piles.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(pile.X, Is.EqualTo(_UNSEEN_X));
            Assert.That(pile.Y, Is.EqualTo(_UNSEEN_Y));
            Assert.That(pile.Quantity, Is.EqualTo(10));
            Assert.That(pile.IsObserved, Is.False);
        }
    }

    [Test, Description("Seeing a tile empty is news too, so a remembered pile that has gone is forgotten the moment the tile is watched again.")]
    public async Task ShouldForgetAPileThatIsGoneFromAWatchedTileAsync()
    {
        await AddMemoryAsync(_PLAYER_ID, SeenTileId, quantityWhole: 10);

        ServiceResult<PlayerTileAssets> result = await HandleAsync();

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.SuccessValue!.Piles, Is.Empty);
            Assert.That(await context.PlayerKnownTileAssets.AnyAsync(), Is.False);
        }
    }

    [Test, Description("A pile on a tile the Player has never watched while it lay there is not disclosed at all, which is the point of keeping a memory.")]
    public async Task ShouldDiscloseNothingOfAPileNeverSeenAsync()
    {
        await AddPileAsync(UnseenTileId, quantityWhole: 20);

        ServiceResult<PlayerTileAssets> result = await HandleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.SuccessValue!.Piles, Is.Empty);
            Assert.That(result.SuccessValue.Assets, Is.Empty, "The Assets beside the piles name only what the piles name.");
        }
    }

    [Test, Description("Each Player remembers for themselves, so refreshing one Player's memory of a tile leaves another's stale view of it alone.")]
    public async Task ShouldLeaveAnotherPlayersMemoryAloneAsync()
    {
        await AddPileAsync(SeenTileId, quantityWhole: 20);
        await AddMemoryAsync(_OTHER_PLAYER_ID, SeenTileId, quantityWhole: 5);

        await HandleAsync();

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        PlayerKnownTileAsset theirs = await context.PlayerKnownTileAssets.SingleAsync(row => row.PlayerId == _OTHER_PLAYER_ID);

        Assert.That(theirs.Quantity, Is.EqualTo(Raw(5)));
    }

    private async Task<ServiceResult<PlayerTileAssets>> HandleAsync()
    {
        return await _handler.Handle(new GetPlayerTileAssetsRequest(_GAME_ID, _PLAYER_ID), CancellationToken.None);
    }

    private static int TileId(int x, int y)
    {
        return _OFFSET + (y * _MAP_WIDTH) + x;
    }

    private static long Raw(int wholeUnits)
    {
        return ScaledAmount.FromWhole(wholeUnits).RawValue;
    }

    private async Task AddPileAsync(int tileId, int quantityWhole)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.TileAssets.Add(new TileAsset { GameId = _GAME_ID, CampaignMapId = tileId, AssetId = _woodAssetId, Quantity = Raw(quantityWhole), DroppedOnRound = 1 });

        await context.SaveChangesAsync();
    }

    private async Task AddMemoryAsync(int playerId, int tileId, int quantityWhole)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerKnownTileAssets.Add(new PlayerKnownTileAsset
        {
            GameId = _GAME_ID,
            PlayerId = playerId,
            CampaignMapId = tileId,
            AssetId = _woodAssetId,
            Quantity = Raw(quantityWhole)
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
            CampaignMapId = TileId(x, y),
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
}
