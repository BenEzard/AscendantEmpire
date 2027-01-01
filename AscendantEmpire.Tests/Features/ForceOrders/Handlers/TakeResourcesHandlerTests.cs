using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Classes;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.ForceOrders.ContextActions;
using AscendantEmpire.Application.Features.ForceOrders.Handlers;
using AscendantEmpire.Application.Features.Game.Handlers;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.Features.Maps.TileAssets.Services;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.ForceOrders.TakeResources;
using AscendantEmpire.BackendContracts.Turns.GetCurrentCampaignTurn;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Maps.MapResources;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Entities.Structures;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.Domain.Enums.Structures;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.ForceOrders.Handlers;

/// <summary>
/// Tests for <see cref="TakeResourcesHandler"/>: what a redistribution plan leaves behind, and what it refuses.
/// </summary>
/// <remarks>
/// <para>
/// On the containerised tier, for the reasons <c>testing.md</c> names: the order runs inside an explicit transaction, and the two rules that keep a Force
/// from ending up with two holds — <c>CK_AssetBank_KindTargetXor</c> and <c>UX_AssetBank_UnitInstance</c> — are database constraints the in-memory provider
/// does not have.
/// </para>
/// <para>
/// The <b>rules</b> are substituted, not the writers. <see cref="IForceContextActionService"/> stands in for <c>TakeResourcesStrategy</c>, which has its own
/// fixture and is re-run here only to prove the handler asks and obeys; the reader, the provisioning service and the cargo service are all real, because the
/// rows they write are what an order means.
/// </para>
/// <para>
/// The patch every test draws on yields 1.0 Berries per unit, and a Berry weighs one, so a unit of the patch weighs one and a credited balance reads as the
/// units charged. The figures are derived from the Settler design's own Carrying Capacity rather than written out.
/// </para>
/// </remarks>
[TestFixture]
internal class TakeResourcesHandlerTests : GameSqlServerTestBase
{
    private const int _MAP_WIDTH = 4;
    private const int _MAP_HEIGHT = 4;

    /// <summary>Enough movement that a Force paying its whole turn is a visible change rather than a no-op.</summary>
    private const long _STARTING_MOVEMENT = 2_000;

    /// <summary>1.0 Berries per unit of the patch, so a credited balance reads as the units charged.</summary>
    private const long _ONE_PER_UNIT = 1_000;

    /// <summary>An Asset id the catalogue has no row for, which no hold can be given anything of.</summary>
    private const int _UNKNOWN_ASSET_ID = 999_999;

    private const string _BERRIES_ASSET_CODE = "Foodstuffs.PlantFoods.Berries";

    private int _gameId;
    private int _playerId;
    private int _otherPlayerId;
    private int _tileId;
    private int _otherTileId;
    private int _settlerTemplateId;
    private int _berriesAssetId;
    private int _mapResourceTypeId;

    /// <summary>The Settler design's per-individual Carrying Capacity, read off its compiled snapshot.</summary>
    private long _settlerCarryingCapacityRaw;

    private IForceContextActionService _contextActionService = null!;
    private ICampaignTurnService _campaignTurnService = null!;
    private IAssetBankCreditService _creditService = null!;

    [SetUp]
    public async Task SetUpGameAsync()
    {
        await SeedGameAsync(mapWidth: _MAP_WIDTH, mapHeight: _MAP_HEIGHT, numberOfPlayers: 2);

        ServiceResult<int> setupResult = await _service.SetupGameAsync(
            new SetupGameRequest(GalleryMapId: _galleryIndexId, GameName: "Take Resources Game", NumberOfPlayers: 2, BattleMapSize: 50, GenerationSeed: null),
            CancellationToken.None);

        Assert.That(setupResult.HasSucceeded, Is.True, () => string.Join("; ", setupResult.Errors));

        _gameId = setupResult.SuccessValue;

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            int[] playerIds = await context.Players.Where(player => player.GameId == _gameId).OrderBy(player => player.Id).Select(player => player.Id).ToArrayAsync();

            _playerId = playerIds[0];
            _otherPlayerId = playerIds[1];

            int[] tileIds = await context.CampaignMaps
                .Where(tile => tile.GameId == _gameId)
                .OrderBy(tile => tile.CampaignMapId)
                .Select(tile => tile.CampaignMapId)
                .Take(2)
                .ToArrayAsync();

            _tileId = tileIds[0];
            _otherTileId = tileIds[1];

            _settlerTemplateId = await context.UnitTemplates.Where(template => template.Code == "SETTLER").Select(template => template.Id).SingleAsync();
            _berriesAssetId = await context.Assets.Where(asset => asset.Code == _BERRIES_ASSET_CODE).Select(asset => asset.Id).SingleAsync();

            // The seeded design figure rather than a literal: every figure below is derived from it, so recalibrating the catalogue cannot falsify them.
            _settlerCarryingCapacityRaw = await context.CompiledUnitTemplates
                .Where(compiled => compiled.UnitTemplateId == _settlerTemplateId)
                .Select(compiled => compiled.CarryingCapacity)
                .SingleAsync();
        }

        _mapResourceTypeId = await SeedBerryTypeAsync();

        // The rules say yes unless a test says otherwise. The strategy itself is covered by TakeResourcesStrategyTests.
        _contextActionService = Substitute.For<IForceContextActionService>();

        TheRulesSayYes();

        _campaignTurnService = Substitute.For<ICampaignTurnService>();

        // Every credit placed in full. Where a drop is routed is what these tests prove; how a bank spreads it is AssetBankCreditServiceTests'.
        _creditService = Substitute.For<IAssetBankCreditService>();
        _creditService
            .CreditAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<IReadOnlyList<AssetCredit>>(), Arg.Any<CancellationToken>())
            .Returns(call => ServiceResult<IReadOnlyList<AssetCreditPlacement>>.Succeed(
            [
                .. call.ArgAt<IReadOnlyList<AssetCredit>>(1).Select(credit => new AssetCreditPlacement(credit, StorageClassId: 1, RawPlaced: credit.Amount.RawValue, RawUnplaced: 0))
            ]));
    }

    [Test, Description("The whole of a pickup in one pass: the patch is charged, the hold is created and credited, and the Force has paid its turn for it.")]
    public async Task ShouldChargeThePatchCreditTheHoldAndSpendTheTurnAsync()
    {
        ItIsThisPlayersTurn(await OpenFirstPlayerTurnAsync(_gameId));

        int instanceId = await SeedPatchAsync(quantityWhole: PlentifulQuantity);
        int forceId = await SeedForceAsync(healthyCount: 10);

        ServiceResult<TakeResourcesResult> result = await HandleAsync(Plan(forceId, Berries(30)));

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        MapResourceInstance patch = await context.MapResourceInstances.SingleAsync(instance => instance.Id == instanceId);
        UnitInstance force = await context.UnitInstances.SingleAsync(unit => unit.Id == forceId);
        AssetBank bank = await context.AssetBanks.SingleAsync(candidate => candidate.UnitInstanceId == forceId);
        AssetBankBalance balance = await context.AssetBankBalances.SingleAsync(row => row.AssetBankId == bank.Id);
        TakeResourcesForceOutcome outcome = result.SuccessValue!.Forces.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(patch.Quantity, Is.EqualTo(Raw(PlentifulQuantity - 30)), "One Berry per unit, so thirty Berries cost thirty units.");
            Assert.That(force.CampaignMovementRemaining, Is.Zero, "Picking up costs the Force its whole turn.");
            Assert.That(bank.Kind, Is.EqualTo(AssetBankKind.Unit), "The hold is cargo, which is what keeps it out of Empire totals.");
            Assert.That(bank.SettlementId, Is.Null, "Exactly one of the two references is set, as the kind/target constraint demands.");
            Assert.That(balance.AssetId, Is.EqualTo(_berriesAssetId));
            Assert.That(balance.Quantity, Is.EqualTo(Raw(30)));
            Assert.That(outcome.SpentTurn, Is.True);
            Assert.That(outcome.Gained.Single().AssetDisplayName, Is.EqualTo("Berries"));
            Assert.That(outcome.Gained.Single().Amount, Is.EqualTo(30));
            Assert.That(outcome.Shortfall, Is.Empty);
            Assert.That(result.SuccessValue.Resources.Single().UnitsTaken, Is.EqualTo(30));
            Assert.That(result.SuccessValue.Resources.Single().IsExhausted, Is.False);
        }
    }

    [Test, Description("The player drags against their own estimate, so a plan the patch cannot meet empties it and reports the rest short rather than failing.")]
    public async Task ShouldReportAShortfallWhereThePatchHasLessAsync()
    {
        ItIsThisPlayersTurn(await OpenFirstPlayerTurnAsync(_gameId));

        int instanceId = await SeedPatchAsync(quantityWhole: 10);
        int forceId = await SeedForceAsync(healthyCount: 10);

        ServiceResult<TakeResourcesResult> result = await HandleAsync(Plan(forceId, Berries(30)));

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        TakeResourcesForceOutcome outcome = result.SuccessValue!.Forces.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That((await context.MapResourceInstances.SingleAsync(instance => instance.Id == instanceId)).Quantity, Is.Zero);
            Assert.That((await context.AssetBankBalances.SingleAsync()).Quantity, Is.EqualTo(Raw(10)));
            Assert.That(outcome.Gained.Single().Amount, Is.EqualTo(10));
            Assert.That(outcome.Shortfall.Single().Amount, Is.EqualTo(20));
            Assert.That(result.SuccessValue.Resources.Single().IsExhausted, Is.True,
                "A renewable patch is dormant rather than gone, but there is nothing left to take.");
        }
    }

    [Test, Description("A short patch is divided in ascending Force id, so the lower id is met in full and the higher one goes short.")]
    public async Task ShouldServeForcesInAscendingIdAgainstAShortPatchAsync()
    {
        ItIsThisPlayersTurn(await OpenFirstPlayerTurnAsync(_gameId));

        await SeedPatchAsync(quantityWhole: 30);

        int firstForceId = await SeedForceAsync(healthyCount: 10);
        int secondForceId = await SeedForceAsync(healthyCount: 10);

        // Listed out of order, so the ascending-id rule has to come from the handler rather than from however the client listed them.
        ServiceResult<TakeResourcesResult> result = await HandleAsync(Plan(secondForceId, Berries(20)), Plan(firstForceId, Berries(20)));

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        TakeResourcesForceOutcome first = result.SuccessValue!.Forces.Single(outcome => outcome.UnitInstanceId == firstForceId);
        TakeResourcesForceOutcome second = result.SuccessValue.Forces.Single(outcome => outcome.UnitInstanceId == secondForceId);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(first.Gained.Single().Amount, Is.EqualTo(20), "The lower id loads up first.");
            Assert.That(second.Gained.Single().Amount, Is.EqualTo(10), "The second gets only the remainder.");
            Assert.That(second.Shortfall.Single().Amount, Is.EqualTo(10));
        }
    }

    [Test, Description("A Force the patch had nothing left for has done nothing, so it keeps its turn and is given no hold — but is still named in the result.")]
    public async Task ShouldLeaveAForceThatGetsNothingUntouchedAsync()
    {
        ItIsThisPlayersTurn(await OpenFirstPlayerTurnAsync(_gameId));

        await SeedPatchAsync(quantityWhole: 20);

        int firstForceId = await SeedForceAsync(healthyCount: 10);
        int emptyHandedForceId = await SeedForceAsync(healthyCount: 10);

        ServiceResult<TakeResourcesResult> result = await HandleAsync(Plan(firstForceId, Berries(20)), Plan(emptyHandedForceId, Berries(20)));

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        UnitInstance emptyHanded = await context.UnitInstances.SingleAsync(unit => unit.Id == emptyHandedForceId);
        TakeResourcesForceOutcome outcome = result.SuccessValue!.Forces.Single(force => force.UnitInstanceId == emptyHandedForceId);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(emptyHanded.CampaignMovementRemaining, Is.EqualTo(_STARTING_MOVEMENT), "It got nothing, so it has nothing to pay for.");
            Assert.That(await context.AssetBanks.AnyAsync(bank => bank.UnitInstanceId == emptyHandedForceId), Is.False,
                "And it is given no hold, since a hold with nothing in it is not worth a row.");
            Assert.That(outcome.SpentTurn, Is.False);
            Assert.That(outcome.Shortfall.Single().Amount, Is.EqualTo(20), "It is still reported, because the player has to be told who came away empty-handed.");
        }
    }

    [Test, Description("Goods moved between holds come out of the selection rather than off the tile, so a redistribution charges no patch at all.")]
    public async Task ShouldFundOneForceOutOfAnothersHoldAsync()
    {
        ItIsThisPlayersTurn(await OpenFirstPlayerTurnAsync(_gameId));

        int instanceId = await SeedPatchAsync(quantityWhole: PlentifulQuantity);

        int giverId = await SeedForceAsync(healthyCount: 10);
        int receiverId = await SeedForceAsync(healthyCount: 10);

        await SeedHoldAsync(giverId, quantityWhole: 20);

        ServiceResult<TakeResourcesResult> result = await HandleAsync(Plan(giverId, Berries(5)), Plan(receiverId, Berries(15)));

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Dictionary<int, long> carriedByForceId = await CarriedByForceIdAsync(context);
        UnitInstance giver = await context.UnitInstances.SingleAsync(unit => unit.Id == giverId);
        UnitInstance receiver = await context.UnitInstances.SingleAsync(unit => unit.Id == receiverId);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(carriedByForceId[giverId], Is.EqualTo(Raw(5)));
            Assert.That(carriedByForceId[receiverId], Is.EqualTo(Raw(15)));
            Assert.That((await context.MapResourceInstances.SingleAsync(instance => instance.Id == instanceId)).Quantity, Is.EqualTo(Raw(PlentifulQuantity)),
                "Nothing came off the tile: the goods were already in the selection.");
            Assert.That(giver.CampaignMovementRemaining, Is.EqualTo(_STARTING_MOVEMENT), "Handing goods over is free.");
            Assert.That(receiver.CampaignMovementRemaining, Is.Zero, "Receiving in an exchange costs the whole turn, the same as picking up.");
            Assert.That(result.SuccessValue!.Resources, Is.Empty);
            Assert.That(result.SuccessValue.Dropped, Is.Empty);
        }
    }

    [Test, Description("Goods a Force gives up that no other Force takes lie on the tile for anyone to pick up, and putting them down is free.")]
    public async Task ShouldLeaveWhatNoForceTakesOnTheTileAsync()
    {
        ItIsThisPlayersTurn(await OpenFirstPlayerTurnAsync(_gameId));

        int forceId = await SeedForceAsync(healthyCount: 10);

        await SeedHoldAsync(forceId, quantityWhole: 20);

        ServiceResult<TakeResourcesResult> result = await HandleAsync(Plan(forceId));

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        TileAsset pile = await context.TileAssets.SingleAsync();
        UnitInstance force = await context.UnitInstances.SingleAsync(unit => unit.Id == forceId);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(pile.CampaignMapId, Is.EqualTo(_tileId));
            Assert.That(pile.AssetId, Is.EqualTo(_berriesAssetId));
            Assert.That(pile.Quantity, Is.EqualTo(Raw(20)));
            Assert.That(pile.DroppedOnRound, Is.EqualTo(1));
            Assert.That(await context.AssetBankBalances.AnyAsync(), Is.False);
            Assert.That(force.CampaignMovementRemaining, Is.EqualTo(_STARTING_MOVEMENT), "Dropping is free.");
            Assert.That(result.SuccessValue!.Dropped.Single().Amount, Is.EqualTo(20));
        }
    }

    [Test, Description("Picking up from a pile is picking up, so it charges the pile and costs the Force its turn.")]
    public async Task ShouldTakeFromAPileAndSpendTheTurnAsync()
    {
        ItIsThisPlayersTurn(await OpenFirstPlayerTurnAsync(_gameId));

        await SeedPileAsync(quantityWhole: 10);
        int forceId = await SeedForceAsync(healthyCount: 10);

        ServiceResult<TakeResourcesResult> result = await HandleAsync(Plan(forceId, Berries(6)));

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That((await context.TileAssets.SingleAsync()).Quantity, Is.EqualTo(Raw(4)));
            Assert.That((await CarriedByForceIdAsync(context))[forceId], Is.EqualTo(Raw(6)));
            Assert.That((await context.UnitInstances.SingleAsync(unit => unit.Id == forceId)).CampaignMovementRemaining, Is.Zero);
            Assert.That(result.SuccessValue!.Forces.Single().Gained.Single().Amount, Is.EqualTo(6));
            Assert.That(result.SuccessValue.Resources, Is.Empty, "No MapResource was drawn on.");
        }
    }

    [Test, Description("A pile is drawn down before any patch, since it is goods already gathered and it expires where a patch does not.")]
    public async Task ShouldDrawThePileBeforeThePatchAsync()
    {
        ItIsThisPlayersTurn(await OpenFirstPlayerTurnAsync(_gameId));

        int instanceId = await SeedPatchAsync(quantityWhole: PlentifulQuantity);
        await SeedPileAsync(quantityWhole: 3);
        int forceId = await SeedForceAsync(healthyCount: 10);

        ServiceResult<TakeResourcesResult> result = await HandleAsync(Plan(forceId, Berries(5)));

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await context.TileAssets.AnyAsync(), Is.False, "An emptied pile is removed rather than left at zero.");
            Assert.That((await context.MapResourceInstances.SingleAsync(instance => instance.Id == instanceId)).Quantity, Is.EqualTo(Raw(PlentifulQuantity - 2)));
            Assert.That((await CarriedByForceIdAsync(context))[forceId], Is.EqualTo(Raw(5)));
        }
    }

    [Test, Description("One order draws on the other Forces' holds first, then the pile, then the patch, and drops nothing when it is all taken.")]
    public async Task ShouldSettleTheGivePoolThenThePileThenThePatchAsync()
    {
        ItIsThisPlayersTurn(await OpenFirstPlayerTurnAsync(_gameId));

        int instanceId = await SeedPatchAsync(quantityWhole: PlentifulQuantity);
        await SeedPileAsync(quantityWhole: 3);

        int giverId = await SeedForceAsync(healthyCount: 10);
        int receiverId = await SeedForceAsync(healthyCount: 10);

        await SeedHoldAsync(giverId, quantityWhole: 4);

        ServiceResult<TakeResourcesResult> result = await HandleAsync(Plan(giverId), Plan(receiverId, Berries(10)));

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That((await CarriedByForceIdAsync(context))[receiverId], Is.EqualTo(Raw(10)));
            Assert.That(await context.TileAssets.AnyAsync(), Is.False);
            Assert.That((await context.MapResourceInstances.SingleAsync(instance => instance.Id == instanceId)).Quantity, Is.EqualTo(Raw(PlentifulQuantity - 3)));
            Assert.That(result.SuccessValue!.Dropped, Is.Empty);
            Assert.That(result.SuccessValue.Returned, Is.Empty);
        }
    }

    [Test, Description("A pile holds whole units, so cargo carried in fractions leaves its whole units on the tile and the fraction is discarded.")]
    public async Task ShouldPileOnlyTheWholeUnitsOfFractionalCargoAsync()
    {
        ItIsThisPlayersTurn(await OpenFirstPlayerTurnAsync(_gameId));

        int forceId = await SeedForceAsync(healthyCount: 10);

        await SeedHoldAsync(forceId, quantityWhole: 10, extraRaw: ScaledAmount.Scale / 2);

        ServiceResult<TakeResourcesResult> result = await HandleAsync(Plan(forceId));

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await context.AssetBankBalances.AnyAsync(), Is.False, "The hold is emptied, fraction and all.");
            Assert.That((await context.TileAssets.SingleAsync()).Quantity, Is.EqualTo(Raw(10)));
            Assert.That(result.SuccessValue!.Dropped.Single().Amount, Is.EqualTo(10));
        }
    }

    [Test, Description("Dropping in the player's own settlement's territory stores the goods rather than leaving them on the ground, and the result says so.")]
    public async Task ShouldBankADropInOwnTerritoryAsync()
    {
        ItIsThisPlayersTurn(await OpenFirstPlayerTurnAsync(_gameId));

        await SeedOwnSettlementOnTileAsync();

        int forceId = await SeedForceAsync(healthyCount: 10);

        await SeedHoldAsync(forceId, quantityWhole: 20);

        ServiceResult<TakeResourcesResult> result = await HandleAsync(Plan(forceId));

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.SuccessValue!.Banked.Single().Amount, Is.EqualTo(20));
            Assert.That(result.SuccessValue.Dropped, Is.Empty);
            Assert.That(await context.TileAssets.AnyAsync(), Is.False);
        }
    }

    [Test, Description("Berries put down beside the berry patch go back into it, so the land is not credited with a loose pile it already grows.")]
    public async Task ShouldReturnDroppedBerriesToTheBerryPatchAsync()
    {
        ItIsThisPlayersTurn(await OpenFirstPlayerTurnAsync(_gameId));

        int instanceId = await SeedPatchAsync(quantityWhole: PlentifulQuantity);
        int forceId = await SeedForceAsync(healthyCount: 10);

        await SeedHoldAsync(forceId, quantityWhole: 20);

        // Its whole hold left out of the plan, which is the player emptying it.
        ServiceResult<TakeResourcesResult> result = await HandleAsync(Plan(forceId));

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        UnitInstance force = await context.UnitInstances.SingleAsync(unit => unit.Id == forceId);
        TakeResourcesForceOutcome outcome = result.SuccessValue!.Forces.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await context.AssetBankBalances.AnyAsync(), Is.False, "An emptied balance is deleted rather than left as a zero.");
            Assert.That((await context.MapResourceInstances.SingleAsync(instance => instance.Id == instanceId)).Quantity, Is.EqualTo(Raw(PlentifulQuantity + 20)),
                "One Berry per unit, so twenty Berries are twenty units back in the patch.");
            Assert.That(await context.TileAssets.AnyAsync(), Is.False);
            Assert.That(force.CampaignMovementRemaining, Is.EqualTo(_STARTING_MOVEMENT), "Dropping is free.");
            Assert.That(outcome.SpentTurn, Is.False);
            Assert.That(outcome.GaveAway.Single().Amount, Is.EqualTo(20));
            Assert.That(result.SuccessValue.Returned.Single().Amount, Is.EqualTo(20));
            Assert.That(result.SuccessValue.Dropped, Is.Empty);
        }
    }

    [Test, Description("An Asset is charged against its instance on its own, so carrying off one of a patch's yields lowers what is left of the other.")]
    public async Task ShouldLowerASiblingYieldWhenOneIsTakenAsync()
    {
        ItIsThisPlayersTurn(await OpenFirstPlayerTurnAsync(_gameId));

        int hidesAssetId = await AddYieldAsync("RawMaterials.RawMaterials.Hides", amountPerUnit: _ONE_PER_UNIT);

        int instanceId = await SeedPatchAsync(quantityWhole: 10);
        int forceId = await SeedForceAsync(healthyCount: 10);

        ServiceResult<TakeResourcesResult> result = await HandleAsync(Plan(forceId, Berries(10)));

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That((await context.MapResourceInstances.SingleAsync(instance => instance.Id == instanceId)).Quantity, Is.Zero,
                "Ten Berries cost the whole patch, taking the hides with it.");
            Assert.That(await context.AssetBankBalances.AnyAsync(balance => balance.AssetId == hidesAssetId), Is.False,
                "The yield the player did not ask for is simply not extracted.");
        }
    }

    [Test, Description("A second order tops up the hold the Force already has, since provisioning hands back the existing bank rather than failing the unique index.")]
    public async Task ShouldReuseTheHoldOnASecondOrderAsync()
    {
        ItIsThisPlayersTurn(await OpenFirstPlayerTurnAsync(_gameId));

        int instanceId = await SeedPatchAsync(quantityWhole: 10);
        int forceId = await SeedForceAsync(healthyCount: 10);

        Assert.That((await HandleAsync(Plan(forceId, Berries(10)))).HasSucceeded, Is.True);

        // The first order spent the Force's turn and emptied the patch; the strategy is substituted, so only the handler's own writes are under test here.
        await RestoreMovementAsync(forceId);
        await RefillPatchAsync(instanceId, quantityWhole: 10);

        ServiceResult<TakeResourcesResult> second = await HandleAsync(Plan(forceId, Berries(20)));

        Assert.That(second.HasSucceeded, Is.True, () => string.Join("; ", second.Errors));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await context.AssetBanks.CountAsync(bank => bank.UnitInstanceId == forceId), Is.EqualTo(1),
                "One hold per Force, whatever it has carried before.");
            Assert.That((await context.AssetBankBalances.SingleAsync()).Quantity, Is.EqualTo(Raw(20)));
            Assert.That((await context.MapResourceInstances.SingleAsync(instance => instance.Id == instanceId)).Quantity, Is.Zero);
        }
    }

    [Test, Description("A plan weighing more than a hold can take is refused whole rather than clamped, since the dialog priced every drag against the same budget.")]
    public async Task ShouldRefuseAnOverloadedHoldAsync()
    {
        ItIsThisPlayersTurn(await OpenFirstPlayerTurnAsync(_gameId));

        int instanceId = await SeedPatchAsync(quantityWhole: PlentifulQuantity);
        int forceId = await SeedForceAsync(healthyCount: 10);

        ServiceResult<TakeResourcesResult> result = await HandleAsync(Plan(forceId, Berries(31)));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.One.Contains("cannot carry everything the order gives it"));
        }

        await AssertNothingMovedAsync(instanceId, quantityWhole: PlentifulQuantity);
    }

    [Test, Description("A Force of nothing but casualties can carry nothing, so giving it anything is refused rather than silently dropped.")]
    public async Task ShouldRefuseGivingAnythingToAForceWithNoHealthyIndividualsAsync()
    {
        ItIsThisPlayersTurn(await OpenFirstPlayerTurnAsync(_gameId));

        int instanceId = await SeedPatchAsync(quantityWhole: PlentifulQuantity);
        int forceId = await SeedForceAsync(healthyCount: 0, injuredCount: 10);

        ServiceResult<TakeResourcesResult> result = await HandleAsync(Plan(forceId, Berries(1)));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.One.Contains("cannot carry everything the order gives it"));
        }

        await AssertNothingMovedAsync(instanceId, quantityWhole: PlentifulQuantity);
    }

    [Test, Description("A Force already carrying an Asset the catalogue gives no weight can still plan around it, rather than being locked out of the dialog.")]
    public async Task ShouldLetAForceKeepAnAssetWithNoCarryingWeightAsync()
    {
        ItIsThisPlayersTurn(await OpenFirstPlayerTurnAsync(_gameId));

        int weightlessAssetId = await ClearCarryingWeightAsync("RawMaterials.RawMaterials.Hides");

        await SeedPatchAsync(quantityWhole: PlentifulQuantity);

        int forceId = await SeedForceAsync(healthyCount: 10);
        await SeedHoldAsync(forceId, quantityWhole: 20, assetId: weightlessAssetId);

        ServiceResult<TakeResourcesResult> result = await HandleAsync(Plan(forceId, (weightlessAssetId, 20), Berries(10)));

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Dictionary<int, long> carriedByAssetId = await context.AssetBankBalances.ToDictionaryAsync(row => row.AssetId, row => row.Quantity);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(carriedByAssetId[weightlessAssetId], Is.EqualTo(Raw(20)), "What it was already carrying is left where it is.");
            Assert.That(carriedByAssetId[_berriesAssetId], Is.EqualTo(Raw(10)));
        }
    }

    [Test, Description("An Asset the catalogue gives no weight still cannot arrive, since there is no weight at which more of it would fit.")]
    public async Task ShouldRefuseTakingOnMoreOfAnAssetWithNoCarryingWeightAsync()
    {
        ItIsThisPlayersTurn(await OpenFirstPlayerTurnAsync(_gameId));

        int weightlessAssetId = await ClearCarryingWeightAsync("RawMaterials.RawMaterials.Hides");

        int instanceId = await SeedPatchAsync(quantityWhole: PlentifulQuantity);

        int forceId = await SeedForceAsync(healthyCount: 10);
        await SeedHoldAsync(forceId, quantityWhole: 20, assetId: weightlessAssetId);

        ServiceResult<TakeResourcesResult> result = await HandleAsync(Plan(forceId, (weightlessAssetId, 25)));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.One.Contains("cannot be carried"));
        }

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That((await context.MapResourceInstances.SingleAsync(instance => instance.Id == instanceId)).Quantity, Is.EqualTo(Raw(PlentifulQuantity)));
            Assert.That((await context.AssetBankBalances.SingleAsync()).Quantity, Is.EqualTo(Raw(20)), "The hold it refused to add to is left exactly as it was.");
        }
    }

    [Test, Description("An Asset no hold could ever take is refused outright, since a plan naming one is a hand-written body rather than anything the dialog produced.")]
    public async Task ShouldRefuseAnAssetThatCannotBeCarriedAsync()
    {
        ItIsThisPlayersTurn(await OpenFirstPlayerTurnAsync(_gameId));

        int instanceId = await SeedPatchAsync(quantityWhole: PlentifulQuantity);
        int forceId = await SeedForceAsync(healthyCount: 10);

        ServiceResult<TakeResourcesResult> result = await HandleAsync(Plan(forceId, (_UNKNOWN_ASSET_ID, 1)));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.One.Contains("cannot be carried"));
        }

        await AssertNothingMovedAsync(instanceId, quantityWhole: PlentifulQuantity);
    }

    [Test, Description("The take rules judge only the Forces about to receive something, so a plan that merely empties a hold goes through a blocked button.")]
    public async Task ShouldNotJudgeAForceThatOnlyGivesAsync()
    {
        ItIsThisPlayersTurn(await OpenFirstPlayerTurnAsync(_gameId));

        TheRulesSayNo("Settler has already moved this turn. Managing cargo costs a full turn.");

        await SeedPatchAsync(quantityWhole: PlentifulQuantity);

        int forceId = await SeedForceAsync(healthyCount: 10);
        await SeedHoldAsync(forceId, quantityWhole: 20);

        ServiceResult<TakeResourcesResult> result = await HandleAsync(Plan(forceId));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));
            Assert.That(result.SuccessValue!.Returned.Single().Amount, Is.EqualTo(20), "A berry patch stands on the tile, so the berries go back into it.");
        }
    }

    [Test, Description("The whole order is the selection the rules see, so a receiver on a bare tile is offered the action by its giver's cargo, while only the receiver is judged.")]
    public async Task ShouldJudgeOnlyTheReceiverAgainstTheWholeOrderAsync()
    {
        ItIsThisPlayersTurn(await OpenFirstPlayerTurnAsync(_gameId));

        int givingForceId = await SeedForceAsync(healthyCount: 10);
        int receivingForceId = await SeedForceAsync(healthyCount: 10);
        await SeedHoldAsync(givingForceId, quantityWhole: 20);

        ServiceResult<TakeResourcesResult> result = await HandleAsync(Plan(givingForceId), Plan(receivingForceId, Berries(20)));

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        await _contextActionService.Received(1).EvaluateActionForAsync(
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Is<IReadOnlyCollection<int>>(ids => ids.Order().SequenceEqual(new[] { givingForceId, receivingForceId }.Order())),
            Arg.Is<IReadOnlyCollection<int>>(ids => ids.SequenceEqual(new[] { receivingForceId })),
            ForceActionType.TakeResources,
            Arg.Any<CancellationToken>());
    }

    [Test, Description("The strategy's refusal is passed through word for word, so the player reads the same reason the disabled button would have shown.")]
    public async Task ShouldRefuseWithTheStrategysOwnReasonsAsync()
    {
        ItIsThisPlayersTurn(await OpenFirstPlayerTurnAsync(_gameId));

        TheRulesSayNo("Settler has already moved this turn. Managing cargo costs a full turn.");

        int instanceId = await SeedPatchAsync(quantityWhole: PlentifulQuantity);
        int forceId = await SeedForceAsync(healthyCount: 10);

        ServiceResult<TakeResourcesResult> result = await HandleAsync(Plan(forceId, Berries(10)));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.One.Contains("has already moved this turn"));
        }

        await AssertNothingMovedAsync(instanceId, quantityWhole: PlentifulQuantity);
    }

    [Test, Description("Another player's turn refuses the order, since the toolbar does not check whose turn it is and the write path has to.")]
    public async Task ShouldRefuseWhenItIsAnotherPlayersTurnAsync()
    {
        ItIsTheOtherPlayersTurn(await OpenFirstPlayerTurnAsync(_gameId));

        int instanceId = await SeedPatchAsync(quantityWhole: PlentifulQuantity);
        int forceId = await SeedForceAsync(healthyCount: 10);

        ServiceResult<TakeResourcesResult> result = await HandleAsync(Plan(forceId, Berries(10)));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Forbidden));
            Assert.That(result.Errors, Has.One.Contains("turn, so you cannot manage cargo yet"));
        }

        await AssertNothingMovedAsync(instanceId, quantityWhole: PlentifulQuantity);
    }

    [Test, Description("A Force belonging to someone else is refused outright, so a stolen id cannot load another player's Force up.")]
    public async Task ShouldRefuseAnotherPlayersForceAsync()
    {
        ItIsThisPlayersTurn(await OpenFirstPlayerTurnAsync(_gameId));

        int instanceId = await SeedPatchAsync(quantityWhole: PlentifulQuantity);
        int foreignForceId = await SeedForceAsync(healthyCount: 10, playerId: _otherPlayerId);

        ServiceResult<TakeResourcesResult> result = await HandleAsync(Plan(foreignForceId, Berries(10)));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Forbidden));
        }

        await AssertNothingMovedAsync(instanceId, quantityWhole: PlentifulQuantity);
    }

    [Test, Description("A Force id that matches nothing is not found, which is what stops an order against a Force that has since been wiped out.")]
    public async Task ShouldRefuseAForceThatDoesNotExistAsync()
    {
        ItIsThisPlayersTurn(await OpenFirstPlayerTurnAsync(_gameId));

        int instanceId = await SeedPatchAsync(quantityWhole: PlentifulQuantity);

        ServiceResult<TakeResourcesResult> result = await HandleAsync(Plan(999_999, Berries(10)));

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));

        await AssertNothingMovedAsync(instanceId, quantityWhole: PlentifulQuantity);
    }

    [Test, Description("A patch this player has not discovered supplies nothing, since the reader is asked again rather than the dialog's view being trusted.")]
    public async Task ShouldSupplyNothingFromAPatchThePlayerHasNotDiscoveredAsync()
    {
        ItIsThisPlayersTurn(await OpenFirstPlayerTurnAsync(_gameId));

        int instanceId = await SeedPatchAsync(quantityWhole: PlentifulQuantity, isDiscovered: false);
        int forceId = await SeedForceAsync(healthyCount: 10);

        ServiceResult<TakeResourcesResult> result = await HandleAsync(Plan(forceId, Berries(10)));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));
            Assert.That(result.SuccessValue!.Forces.Single().Shortfall.Single().Amount, Is.EqualTo(10));
        }

        await AssertNothingMovedAsync(instanceId, quantityWhole: PlentifulQuantity);
    }

    [Test, Description("A patch on another tile supplies nothing, so a stale instance id cannot draw goods from across the map.")]
    public async Task ShouldSupplyNothingFromAPatchOnAnotherTileAsync()
    {
        ItIsThisPlayersTurn(await OpenFirstPlayerTurnAsync(_gameId));

        int instanceId = await SeedPatchAsync(quantityWhole: PlentifulQuantity, tileId: _otherTileId);
        int forceId = await SeedForceAsync(healthyCount: 10);

        ServiceResult<TakeResourcesResult> result = await HandleAsync(Plan(forceId, Berries(10)));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));
            Assert.That(result.SuccessValue!.Forces.Single().Shortfall.Single().Amount, Is.EqualTo(10));
        }

        await AssertNothingMovedAsync(instanceId, quantityWhole: PlentifulQuantity);
    }

    [Test, Description("One plan cannot span two tiles, so a selection standing apart is refused rather than having a tile picked for it.")]
    public async Task ShouldRefuseASelectionSpanningTwoTilesAsync()
    {
        ItIsThisPlayersTurn(await OpenFirstPlayerTurnAsync(_gameId));

        int instanceId = await SeedPatchAsync(quantityWhole: PlentifulQuantity);

        int hereForceId = await SeedForceAsync(healthyCount: 10);
        int thereForceId = await SeedForceAsync(healthyCount: 10, tileId: _otherTileId);

        ServiceResult<TakeResourcesResult> result = await HandleAsync(Plan(hereForceId, Berries(10)), Plan(thereForceId, Berries(10)));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.One.Contains("not all on the same tile"));
        }

        await AssertNothingMovedAsync(instanceId, quantityWhole: PlentifulQuantity);
    }

    [Test, Description("An empty plan is a malformed request, caught by validation rather than reaching the database as an order over nothing.")]
    public async Task ShouldRefuseAnEmptyPlanAsync()
    {
        ItIsThisPlayersTurn(await OpenFirstPlayerTurnAsync(_gameId));

        int instanceId = await SeedPatchAsync(quantityWhole: PlentifulQuantity);

        ServiceResult<TakeResourcesResult> result = await HandleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.One.Contains("At least one Force is required."));
        }

        await AssertNothingMovedAsync(instanceId, quantityWhole: PlentifulQuantity);
    }

    [Test, Description("One plan per Force: a Force named twice is a body built wrong, and guessing which of the two was meant would be inventing a plan.")]
    public async Task ShouldRefuseAForceNamedTwiceAsync()
    {
        ItIsThisPlayersTurn(await OpenFirstPlayerTurnAsync(_gameId));

        int instanceId = await SeedPatchAsync(quantityWhole: PlentifulQuantity);
        int forceId = await SeedForceAsync(healthyCount: 10);

        ServiceResult<TakeResourcesResult> result = await HandleAsync(Plan(forceId, Berries(10)), Plan(forceId, Berries(20)));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.One.Contains("appear more than once in the order"));
        }

        await AssertNothingMovedAsync(instanceId, quantityWhole: PlentifulQuantity);
    }

    [Test, Description("One line per Asset, for the same reason: two figures for one hold are two plans, not one.")]
    public async Task ShouldRefuseAnAssetNamedTwiceAsync()
    {
        ItIsThisPlayersTurn(await OpenFirstPlayerTurnAsync(_gameId));

        int instanceId = await SeedPatchAsync(quantityWhole: PlentifulQuantity);
        int forceId = await SeedForceAsync(healthyCount: 10);

        ServiceResult<TakeResourcesResult> result = await HandleAsync(Plan(forceId, Berries(10), Berries(20)));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.One.Contains("names the same asset more than once"));
        }

        await AssertNothingMovedAsync(instanceId, quantityWhole: PlentifulQuantity);
    }

    /// <summary>A quantity of whole Berries as the balances store it.</summary>
    private static long Raw(int wholeUnits)
    {
        return ScaledAmount.FromWhole(wholeUnits).RawValue;
    }

    /// <summary>A line of Berries for a plan, which is what the patch yields and what every hold here carries.</summary>
    private (int AssetId, int Quantity) Berries(int quantity)
    {
        return (_berriesAssetId, quantity);
    }

    private static TakeResourcesPlannedForce Plan(int forceId, params (int AssetId, int Quantity)[] carrying)
    {
        return new TakeResourcesPlannedForce(forceId, [.. carrying.Select(line => new TakeResourcesPlannedAsset(line.AssetId, line.Quantity))]);
    }

    /// <summary>A patch no plan here can empty, so a test about the write is never also a test about the shortfall.</summary>
    private int PlentifulQuantity => (int)ScaledAmount.FromRaw(_settlerCarryingCapacityRaw * 1_000).ToWholeRoundedDown();

    private void TheRulesSayYes()
    {
        _contextActionService
            .EvaluateActionForAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<ForceActionType>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<ForceActionAvailability>.Succeed(ForceActionAvailability.Available()));
    }

    private void TheRulesSayNo(string reason)
    {
        _contextActionService
            .EvaluateActionForAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<ForceActionType>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<ForceActionAvailability>.Succeed(ForceActionAvailability.Blocked([reason])));
    }

    private void ItIsThisPlayersTurn(int playerTurnId)
    {
        _campaignTurnService
            .GetCurrentCampaignTurnAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<CurrentCampaignTurn>.Succeed(new CurrentCampaignTurn
            {
                PlayerId = _playerId,
                PlayerTurnId = playerTurnId,
                CurrentRoundNumber = 1,
                FactionName = "Us"
            }));
    }

    private void ItIsTheOtherPlayersTurn(int playerTurnId)
    {
        _campaignTurnService
            .GetCurrentCampaignTurnAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<CurrentCampaignTurn>.Succeed(new CurrentCampaignTurn
            {
                PlayerId = _otherPlayerId,
                PlayerTurnId = playerTurnId,
                CurrentRoundNumber = 1,
                FactionName = "Them"
            }));
    }

    private async Task<ServiceResult<TakeResourcesResult>> HandleAsync(params TakeResourcesPlannedForce[] plans)
    {
        var handler = new TakeResourcesHandler(
            NullLogger<TakeResourcesHandler>.Instance,
            DbFactory,
            new OwnCampaignTurnService(NullLogger<OwnCampaignTurnService>.Instance, _campaignTurnService),
            _contextActionService,
            new TakeableMapResourceReader(NullLogger<TakeableMapResourceReader>.Instance),
            new AssetBankProvisioningService(
                NullLogger<AssetBankProvisioningService>.Instance,
                new AssetNetworkConnectivityService(NullLogger<AssetNetworkConnectivityService>.Instance)),
            new AssetBankCargoService(NullLogger<AssetBankCargoService>.Instance),
            new ForceCarryingCapacityReader(new PlayerCarryingCapacityReader()),
            new TileAssetReader(),
            new TileAssetDropService(NullLogger<TileAssetDropService>.Instance, _creditService));

        return await handler.Handle(new TakeResourcesRequest(_gameId, _playerId, plans), CancellationToken.None);
    }

    /// <summary>What each Force is carrying of Berries, keyed by Force id.</summary>
    private static async Task<Dictionary<int, long>> CarriedByForceIdAsync(AscendantEmpireContext context)
    {
        return await context.AssetBanks
            .Where(bank => bank.UnitInstanceId != null)
            .Join(context.AssetBankBalances, bank => bank.Id, balance => balance.AssetBankId, (bank, balance) => new { bank.UnitInstanceId, balance.Quantity })
            .ToDictionaryAsync(row => row.UnitInstanceId!.Value, row => row.Quantity);
    }

    /// <summary>Asserts the patch is untouched and nothing was loaded, which is what a refusal has to leave behind.</summary>
    private async Task AssertNothingMovedAsync(int mapResourceInstanceId, int quantityWhole)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        MapResourceInstance patch = await context.MapResourceInstances.SingleAsync(instance => instance.Id == mapResourceInstanceId);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(patch.Quantity, Is.EqualTo(Raw(quantityWhole)));
            Assert.That(await context.AssetBankBalances.AnyAsync(), Is.False, "Nothing is credited by a refused order.");
        }
    }

    /// <summary>
    /// The berry patch type every test draws on: gatherable, freely worked, yielding 1.0 Berries per unit.
    /// </summary>
    /// <remarks>
    /// Authored here rather than run through <c>BerriesSeedData</c>, because the seed also drives habitats and instantiation, and these tests place their
    /// own patch exactly where the Forces stand.
    /// </remarks>
    private async Task<int> SeedBerryTypeAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var category = new MapResourceCategory { Code = "plant-foods", DisplayName = "Plant Foods", SortOrder = 1 };
        context.MapResourceCategories.Add(category);

        await context.SaveChangesAsync();

        var type = new MapResourceType
        {
            Code = "test-berries",
            DisplayName = "Berry Patch",
            MapResourceCategoryId = category.Id,
            SortOrder = 1,
            IconPath = "/map-resources/berries.png",
            IsRenewable = true,
            ExtractionMethod = ExtractionMethod.Gather,
            DiscoveryLikelihood = 1m
        };

        context.MapResourceTypes.Add(type);
        await context.SaveChangesAsync();

        context.MapResourceTypeYields.Add(new MapResourceTypeYield
        {
            MapResourceTypeId = type.Id,
            AssetId = _berriesAssetId,
            AmountPerUnit = _ONE_PER_UNIT,
            IsEnabledByDefault = true
        });

        await context.SaveChangesAsync();

        return type.Id;
    }

    /// <summary>Adds a second yield to the berry patch type, and returns the Asset's id.</summary>
    private async Task<int> AddYieldAsync(string assetCode, long amountPerUnit)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int assetId = await context.Assets.Where(asset => asset.Code == assetCode).Select(asset => asset.Id).SingleAsync();

        context.MapResourceTypeYields.Add(new MapResourceTypeYield
        {
            MapResourceTypeId = _mapResourceTypeId,
            AssetId = assetId,
            AmountPerUnit = amountPerUnit,
            IsEnabledByDefault = true
        });

        await context.SaveChangesAsync();

        return assetId;
    }

    /// <summary>A patch on the fixture's tile, discovered by the acting player unless told otherwise.</summary>
    private async Task<int> SeedPatchAsync(int quantityWhole, bool isDiscovered = true, int? tileId = null)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var instance = new MapResourceInstance
        {
            GameId = _gameId,
            CampaignMapId = tileId ?? _tileId,
            MapResourceTypeId = _mapResourceTypeId,
            Slot = MapResourceInstance.MIN_SLOT,
            Quantity = Raw(quantityWhole),
            CreatedOnRound = 1
        };

        context.MapResourceInstances.Add(instance);
        await context.SaveChangesAsync();

        if (isDiscovered)
        {
            context.PlayerKnownMapResources.Add(new PlayerKnownMapResource
            {
                GameId = _gameId,
                PlayerId = _playerId,
                MapResourceInstanceId = instance.Id,
                DiscoveredOnRound = 1
            });

            await context.SaveChangesAsync();
        }

        return instance.Id;
    }

    /// <summary>A settler standing on the fixture's tile holding a full turn's movement, saved and ready to load up.</summary>
    private async Task<int> SeedForceAsync(int healthyCount, int? playerId = null, int injuredCount = 0, int? tileId = null)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        UnitInstance force = TestUnits.WithCommand(new UnitInstance
        {
            GameId = _gameId,
            PlayerId = playerId ?? _playerId,
            PopulationAssetId = _civiliansAssetId,
            NationalityPlayerId = playerId ?? _playerId,
            CampaignMapTileId = tileId ?? _tileId,
            UnitTemplateId = _settlerTemplateId,
            InitialStrength = healthyCount + injuredCount,
            HealthyCount = healthyCount,
            InjuredCount = injuredCount,
            CampaignMovementRemaining = _STARTING_MOVEMENT
        });

        context.UnitInstances.Add(force);
        await context.SaveChangesAsync();

        return force.Id;
    }

    /// <summary>Gives a Force its movement back, so a second order can be judged on its own writes rather than on the first one's cost.</summary>
    private async Task RestoreMovementAsync(int forceId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        UnitInstance force = await context.UnitInstances.SingleAsync(unit => unit.Id == forceId);
        force.CampaignMovementRemaining = _STARTING_MOVEMENT;

        await context.SaveChangesAsync();
    }

    /// <summary>Puts a patch's quantity back, standing in for the regrowth a renewable patch gets between Turns.</summary>
    private async Task RefillPatchAsync(int mapResourceInstanceId, int quantityWhole)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        MapResourceInstance patch = await context.MapResourceInstances.SingleAsync(instance => instance.Id == mapResourceInstanceId);
        patch.Quantity = Raw(quantityWhole);

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Takes an Asset's Carrying Weight away, standing in for a catalogue row written before Carrying Weights existed.
    /// </summary>
    /// <remarks>The database is created and dropped per test, so the catalogue this edits is this test's own.</remarks>
    private async Task<int> ClearCarryingWeightAsync(string assetCode)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Asset asset = await context.Assets.SingleAsync(candidate => candidate.Code == assetCode);
        asset.CarryingWeight = null;

        await context.SaveChangesAsync();

        return asset.Id;
    }

    /// <summary>A pile of Berries lying loose on the fixture's tile.</summary>
    private async Task SeedPileAsync(int quantityWhole)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.TileAssets.Add(new TileAsset { GameId = _gameId, CampaignMapId = _tileId, AssetId = _berriesAssetId, Quantity = Raw(quantityWhole), DroppedOnRound = 1 });

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Makes the fixture's tile the territory of a finished Settlement the acting player owns.
    /// </summary>
    /// <remarks>No bank is seeded: the credit service is substituted to place everything, since what a bank does with a credit is its own fixture's business.</remarks>
    private async Task SeedOwnSettlementOnTileAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var hall = new Structure
        {
            Code = "settlement_hall",
            Name = "Settlement Hall",
            RequiresSlotType = TileSlotType.Primary,
            AllowedPositions = PositionOnTile.WholeTile,
            CanBeBuiltOnCampaignMap = true,
            CanBeBuiltOnBattleMap = false,
            DualMapBuildTrigger = false,
            BuildPointsRequired = 100,
            SightRange = 2,
            SightDirection = DetectionDirection.FullRadius,
            Asserts = StructureAssertion.Owned,
            MapImagePath = "hall.png",
            FullImagePath = "hall-full.png"
        };

        context.Structures.Add(hall);
        await context.SaveChangesAsync();

        var structure = new StructureInstance
        {
            GameId = _gameId,
            CampaignMapTileId = _tileId,
            StructureId = hall.Id,
            SlotType = TileSlotType.Primary,
            Position = PositionOnTile.WholeTile,
            OwnedByPlayerId = _playerId,
            CreatedOnTurnId = 0,
            CompletedOnTurnId = 0,
            BuildPointsProgress = 100,
            BuildPointsPerTurn = 10
        };

        context.StructureInstances.Add(structure);
        await context.SaveChangesAsync();

        var settlement = new Settlement
        {
            GameId = _gameId,
            StructureInstanceId = structure.Id,
            FoundingPlayerId = _playerId,
            Name = "Home",
            Tier = SettlementTier.Village,
            FoundedOnRoundNumber = 1,
            FoundedOnTurnId = 0
        };

        context.Settlements.Add(settlement);
        await context.SaveChangesAsync();

        CampaignMap tile = await context.CampaignMaps.SingleAsync(candidate => candidate.CampaignMapId == _tileId);
        tile.OwnedByPlayerId = _playerId;
        tile.OwnedBySettlementId = settlement.Id;

        await context.SaveChangesAsync();
    }

    /// <summary>Gives a Force a hold already carrying an Asset, Berries unless told otherwise, so a plan has something to move out of it.</summary>
    private async Task SeedHoldAsync(int forceId, int quantityWhole, int? assetId = null, long extraRaw = 0)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var bank = new AssetBank
        {
            PlayerId = _playerId,
            Kind = AssetBankKind.Unit,
            UnitInstanceId = forceId
        };

        context.AssetBanks.Add(bank);
        await context.SaveChangesAsync();

        context.AssetBankBalances.Add(new AssetBankBalance
        {
            AssetBankId = bank.Id,
            AssetId = assetId ?? _berriesAssetId,
            Quantity = Raw(quantityWhole) + extraRaw
        });

        await context.SaveChangesAsync();
    }
}
