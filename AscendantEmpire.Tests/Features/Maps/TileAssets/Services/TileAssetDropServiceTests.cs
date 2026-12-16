using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Classes;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Features.Maps.TileAssets.Classes;
using AscendantEmpire.Application.Features.Maps.TileAssets.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Maps.MapResources;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.Domain.Enums.Structures;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Maps.TileAssets.Services;

/// <summary>
/// Tests for <see cref="TileAssetDropService"/>: where a dropped Asset ends up.
/// </summary>
/// <remarks>
/// In-memory: the service only reads and stages ordinary rows, and the bank write is the credit service's, which is substituted here so a full network is
/// just an unplaced figure. The handler's own fixture proves the staged rows commit.
/// </remarks>
[TestFixture]
internal class TileAssetDropServiceTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 10;
    private const int _OTHER_PLAYER_ID = 20;
    private const int _TILE_ID = 1001;
    private const int _ROUND = 5;

    private const int _WOOD_ASSET_ID = 501;
    private const int _BERRIES_ASSET_ID = 502;
    private const int _HIDES_ASSET_ID = 503;

    private const int _OWN_VILLAGE_ID = 31;
    private const int _OWN_UNFINISHED_VILLAGE_ID = 32;
    private const int _OTHER_PLAYERS_VILLAGE_ID = 33;

    private const int _BERRY_PATCH_ID = 71;
    private const int _DEER_ID = 72;

    /// <summary>1.0 of the Asset per unit of the patch.</summary>
    private const long _ONE_PER_UNIT = 1_000;

    private IAssetBankCreditService _creditService = null!;
    private TileAssetDropService _service = null!;

    [SetUp]
    public async Task SetUpAsync()
    {
        _creditService = Substitute.For<IAssetBankCreditService>();
        StubUnplaced(_ => 0);

        _service = new TileAssetDropService(NullLogger<TileAssetDropService>.Instance, _creditService);

        await SeedWorldAsync();
    }

    [Test, Description("A drop in the player's own finished settlement's territory goes into its network's banks rather than onto the ground.")]
    public async Task Drop_OnOwnCompletedSettlementTerritory_BanksIt()
    {
        TileAssetDropOutcome outcome = await DropAsync(Drop(_OWN_VILLAGE_ID, (_WOOD_ASSET_ID, Whole(10))));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(outcome.BankedRawByAssetId[_WOOD_ASSET_ID], Is.EqualTo(Whole(10)));
            Assert.That(outcome.PiledRawByAssetId, Is.Empty);
            Assert.That(await PileAsync(_WOOD_ASSET_ID), Is.Null);
        }
    }

    [Test, Description("A network with too little room banks what fits and leaves the rest on the tile, so nothing dropped is lost to a full store.")]
    public async Task Drop_OnTerritoryWithFullNetwork_PilesTheRemainder()
    {
        StubUnplaced(credit => credit.Amount.RawValue - Whole(20));

        TileAssetDropOutcome outcome = await DropAsync(Drop(_OWN_VILLAGE_ID, (_WOOD_ASSET_ID, Whole(50))));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(outcome.BankedRawByAssetId[_WOOD_ASSET_ID], Is.EqualTo(Whole(20)));
            Assert.That(outcome.PiledRawByAssetId[_WOOD_ASSET_ID], Is.EqualTo(Whole(30)));
            Assert.That((await PileAsync(_WOOD_ASSET_ID))?.Quantity, Is.EqualTo(Whole(30)));
        }
    }

    [Test, Description("Another player's territory is not the dropper's store, so the drop lies on the ground like anywhere else.")]
    public async Task Drop_OnAnotherPlayersTerritory_Piles()
    {
        TileAssetDropOutcome outcome = await DropAsync(Drop(_OTHER_PLAYERS_VILLAGE_ID, (_WOOD_ASSET_ID, Whole(10))));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(outcome.BankedRawByAssetId, Is.Empty);
            Assert.That(outcome.PiledRawByAssetId[_WOOD_ASSET_ID], Is.EqualTo(Whole(10)));
        }

        await _creditService.DidNotReceive().CreditAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<IReadOnlyList<AssetCredit>>(), Arg.Any<CancellationToken>());
    }

    [Test, Description("A settlement still being built has no store to take a drop, so it lies on the ground.")]
    public async Task Drop_OnUnfinishedSettlementTerritory_Piles()
    {
        TileAssetDropOutcome outcome = await DropAsync(Drop(_OWN_UNFINISHED_VILLAGE_ID, (_WOOD_ASSET_ID, Whole(10))));

        Assert.That(outcome.PiledRawByAssetId[_WOOD_ASSET_ID], Is.EqualTo(Whole(10)));
    }

    [Test, Description("Berries dropped beside a berry patch go back into it, converted to the patch's own units.")]
    public async Task Drop_MatchingSingleYieldMapResource_ReturnsUnitsToIt()
    {
        TileAssetDropOutcome outcome = await DropAsync(Drop(null, (_BERRIES_ASSET_ID, Whole(10))));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(outcome.ReturnedRawByAssetId[_BERRIES_ASSET_ID], Is.EqualTo(Whole(10)));
            Assert.That(outcome.PiledRawByAssetId, Is.Empty);
            Assert.That(await QuantityOfAsync(_BERRY_PATCH_ID), Is.EqualTo(Whole(30) + Whole(10)));
        }
    }

    [Test, Description("A patch yielding several Assets never takes one back, since adding units would create its other yields out of nothing.")]
    public async Task Drop_MatchingMultiYieldMapResource_Piles()
    {
        TileAssetDropOutcome outcome = await DropAsync(Drop(null, (_HIDES_ASSET_ID, Whole(10))));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(outcome.PiledRawByAssetId[_HIDES_ASSET_ID], Is.EqualTo(Whole(10)));
            Assert.That(await QuantityOfAsync(_DEER_ID), Is.EqualTo(Whole(8)), "The deer is untouched.");
        }
    }

    [Test, Description("A patch whose other yield this player has switched off still gives it to someone else, so it takes nothing back however single-yield it looks.")]
    public async Task Drop_MultiYieldMapResourceShowingOneYield_Piles()
    {
        TakeableMapResource deerWithHidesOff = Deer() with { Yields = [Yield(_WOOD_ASSET_ID + 100)] };

        TileAssetDropOutcome outcome = await DropAsync(Drop(null, [deerWithHidesOff], (_WOOD_ASSET_ID + 100, Whole(10))));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(outcome.ReturnedRawByAssetId, Is.Empty);
            Assert.That(outcome.PiledRawByAssetId[_WOOD_ASSET_ID + 100], Is.EqualTo(Whole(10)));
            Assert.That(await QuantityOfAsync(_DEER_ID), Is.EqualTo(Whole(8)), "No hides made out of nothing.");
        }
    }

    [Test, Description("An emptied patch is not takeable, so it takes nothing back and the drop lies beside it.")]
    public async Task Drop_EmptiedPatchOfSameAsset_Piles()
    {
        TileAssetDropOutcome outcome = await DropAsync(Drop(null, [], (_BERRIES_ASSET_ID, Whole(10))));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(outcome.PiledRawByAssetId[_BERRIES_ASSET_ID], Is.EqualTo(Whole(10)));
            Assert.That(await QuantityOfAsync(_BERRY_PATCH_ID), Is.EqualTo(Whole(30)));
        }
    }

    [Test, Description("A second drop of the same Asset tops the pile up rather than starting another, and restarts its expiry from the later round.")]
    public async Task Drop_SameAssetTwice_AmalgamatesAndResetsRound()
    {
        await DropAsync(Drop(null, (_WOOD_ASSET_ID, Whole(10))) with { RoundNumber = 3 });
        await DropAsync(Drop(null, (_WOOD_ASSET_ID, Whole(10))) with { RoundNumber = 5 });

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        TileAsset pile = await context.TileAssets.SingleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(pile.Quantity, Is.EqualTo(Whole(20)));
            Assert.That(pile.DroppedOnRound, Is.EqualTo(5));
        }
    }

    [Test, Description("Different Assets dropped together lie as separate piles, one per Asset.")]
    public async Task Drop_DifferentAssets_MakesOnePilePerAsset()
    {
        await DropAsync(Drop(null, [], (_WOOD_ASSET_ID, Whole(10)), (_BERRIES_ASSET_ID, Whole(4))));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Assert.That(
            await context.TileAssets.OrderBy(pile => pile.AssetId).Select(pile => new { pile.AssetId, pile.Quantity }).ToListAsync(),
            Is.EqualTo(new[] { new { AssetId = _WOOD_ASSET_ID, Quantity = Whole(10) }, new { AssetId = _BERRIES_ASSET_ID, Quantity = Whole(4) } }));
    }

    [Test, Description("A pile holds whole units only, so the fraction of a drop is discarded and a drop of under one unit leaves nothing.")]
    public async Task Drop_FractionalAmount_PilesTheWholeUnitsOnly()
    {
        TileAssetDropOutcome outcome = await DropAsync(Drop(null, [], (_WOOD_ASSET_ID, Whole(10) + 500), (_HIDES_ASSET_ID, 500)));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(outcome.PiledRawByAssetId[_WOOD_ASSET_ID], Is.EqualTo(Whole(10)));
            Assert.That(outcome.PiledRawByAssetId.ContainsKey(_HIDES_ASSET_ID), Is.False);
            Assert.That((await PileAsync(_WOOD_ASSET_ID))?.Quantity, Is.EqualTo(Whole(10)));
            Assert.That(await PileAsync(_HIDES_ASSET_ID), Is.Null);
        }
    }

    [Test, Description("Only the part that becomes a pile is rounded down; a bank takes the exact amount, fraction included.")]
    public async Task Drop_FractionalAmountIntoTerritory_BanksTheExactAmount()
    {
        TileAssetDropOutcome outcome = await DropAsync(Drop(_OWN_VILLAGE_ID, (_WOOD_ASSET_ID, Whole(10) + 500)));

        Assert.That(outcome.BankedRawByAssetId[_WOOD_ASSET_ID], Is.EqualTo(Whole(10) + 500));
    }

    private static long Whole(int units)
    {
        return ScaledAmount.FromWhole(units).RawValue;
    }

    /// <summary>
    /// A drop on the test tile, with the berry patch and the deer takeable unless <paramref name="takeable"/> says otherwise.
    /// </summary>
    private static TileAssetDrop Drop(int? ownedBySettlementId, params (int AssetId, long Raw)[] dropped)
    {
        return Drop(ownedBySettlementId, [BerryPatch(), Deer()], dropped);
    }

    private static TileAssetDrop Drop(int? ownedBySettlementId, IReadOnlyCollection<TakeableMapResource> takeable, params (int AssetId, long Raw)[] dropped)
    {
        return new TileAssetDrop(
            _GAME_ID,
            _PLAYER_ID,
            _TILE_ID,
            ownedBySettlementId,
            _ROUND,
            takeable,
            dropped.ToDictionary(line => line.AssetId, line => line.Raw));
    }

    private static TakeableMapResource BerryPatch()
    {
        return new TakeableMapResource(_BERRY_PATCH_ID, 1, 1, "Berries", null, Whole(30), 0.2m, [Yield(_BERRIES_ASSET_ID)]);
    }

    private static TakeableMapResource Deer()
    {
        return new TakeableMapResource(_DEER_ID, 2, 2, "Deer", null, Whole(8), 0.2m, [Yield(_WOOD_ASSET_ID + 100), Yield(_HIDES_ASSET_ID)]);
    }

    private static TakeableMapResourceYield Yield(int assetId)
    {
        return new TakeableMapResourceYield(assetId, $"Asset {assetId}", "/resources/other/placeholder.svg", _ONE_PER_UNIT, Whole(1));
    }

    private async Task<TileAssetDropOutcome> DropAsync(TileAssetDrop drop)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        ServiceResult<TileAssetDropOutcome> result = await _service.DropAsync(context, drop, CancellationToken.None);

        Assert.That(result.HasSucceeded, Is.True, string.Join("; ", result.Errors));

        await context.SaveChangesAsync();

        return result.SuccessValue!;
    }

    private async Task<TileAsset?> PileAsync(int assetId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.TileAssets.SingleOrDefaultAsync(pile => pile.CampaignMapId == _TILE_ID && pile.AssetId == assetId);
    }

    private async Task<long?> QuantityOfAsync(int instanceId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.MapResourceInstances.Where(instance => instance.Id == instanceId).Select(instance => instance.Quantity).SingleAsync();
    }

    /// <summary>
    /// Makes the substituted credit service leave this much of each credit unplaced.
    /// </summary>
    private void StubUnplaced(Func<AssetCredit, long> rawUnplaced)
    {
        _creditService
            .CreditAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<IReadOnlyList<AssetCredit>>(), Arg.Any<CancellationToken>())
            .Returns(call => ServiceResult<IReadOnlyList<AssetCreditPlacement>>.Succeed(
            [
                .. call.ArgAt<IReadOnlyList<AssetCredit>>(1).Select(credit => new AssetCreditPlacement(
                    credit,
                    StorageClassId: 1,
                    RawPlaced: credit.Amount.RawValue - rawUnplaced(credit),
                    RawUnplaced: rawUnplaced(credit)))
            ]));
    }

    /// <summary>
    /// The settlements whose territory the tests drop into, and the two patches standing on the tile.
    /// </summary>
    private async Task SeedWorldAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.StructureInstances.AddRange(
            BuildStructure(id: 101, _PLAYER_ID, completedOnTurnId: 2),
            BuildStructure(id: 102, _PLAYER_ID, completedOnTurnId: null),
            BuildStructure(id: 103, _OTHER_PLAYER_ID, completedOnTurnId: 2));

        context.Settlements.AddRange(
            BuildSettlement(_OWN_VILLAGE_ID, structureInstanceId: 101, _PLAYER_ID),
            BuildSettlement(_OWN_UNFINISHED_VILLAGE_ID, structureInstanceId: 102, _PLAYER_ID),
            BuildSettlement(_OTHER_PLAYERS_VILLAGE_ID, structureInstanceId: 103, _OTHER_PLAYER_ID));

        context.MapResourceInstances.AddRange(
            new MapResourceInstance { Id = _BERRY_PATCH_ID, GameId = _GAME_ID, CampaignMapId = _TILE_ID, MapResourceTypeId = 1, Slot = 1, Quantity = Whole(30) },
            new MapResourceInstance { Id = _DEER_ID, GameId = _GAME_ID, CampaignMapId = _TILE_ID, MapResourceTypeId = 2, Slot = 2, Quantity = Whole(8) });

        // The catalogue's yields, whatever any one Player's switches leave on: the deer gives meat and hides.
        context.MapResourceTypeYields.AddRange(
            new MapResourceTypeYield { MapResourceTypeId = 1, AssetId = _BERRIES_ASSET_ID, AmountPerUnit = _ONE_PER_UNIT, IsEnabledByDefault = true },
            new MapResourceTypeYield { MapResourceTypeId = 2, AssetId = _WOOD_ASSET_ID + 100, AmountPerUnit = _ONE_PER_UNIT, IsEnabledByDefault = true },
            new MapResourceTypeYield { MapResourceTypeId = 2, AssetId = _HIDES_ASSET_ID, AmountPerUnit = _ONE_PER_UNIT, IsEnabledByDefault = false });

        await context.SaveChangesAsync();
    }

    private static StructureInstance BuildStructure(int id, int ownedByPlayerId, int? completedOnTurnId)
    {
        return new StructureInstance
        {
            Id = id,
            GameId = _GAME_ID,
            CampaignMapTileId = _TILE_ID,
            StructureId = 1,
            SlotType = TileSlotType.Primary,
            OwnedByPlayerId = ownedByPlayerId,
            CreatedOnTurnId = 1,
            CompletedOnTurnId = completedOnTurnId
        };
    }

    private static Settlement BuildSettlement(int id, int structureInstanceId, int foundingPlayerId)
    {
        return new Settlement
        {
            Id = id,
            GameId = _GAME_ID,
            StructureInstanceId = structureInstanceId,
            FoundingPlayerId = foundingPlayerId,
            Tier = SettlementTier.Village,
            Population = 100,
            FoundedOnRoundNumber = 1,
            FoundedOnTurnId = 1
        };
    }
}
