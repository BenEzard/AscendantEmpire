using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Settlements.Handlers;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.Settlements.GetSettlementAssetInputs;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Entities.Turns;
using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.Domain.Enums.Structures;
using AscendantEmpire.Domain.Enums.Turns;
using AscendantEmpire.FrontendContracts.Settlements.GetSettlementAssetInputs;
using AscendantEmpire.Tests.Features.Assets;

using Microsoft.Extensions.Logging.Abstractions;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Settlements;

/// <summary>
/// Tests for <see cref="GetSettlementAssetInputsHandler"/>: who may read a Settlement's inputs, and how its harvest records become one run of Rounds per Asset.
/// </summary>
/// <remarks>See <see cref="AssetBankTestBase"/> for the tier and the seeded fixture.</remarks>
[TestFixture]
internal class GetSettlementAssetInputsHandlerTests : AssetBankTestBase
{
    private const int _CURRENT_ROUND = 50;
    private const int _SETTLEMENT_ID = 41;
    private const int _OTHER_SETTLEMENT_ID = 42;

    private int _oakLogId;
    private int _cedarLogId;

    [SetUp]
    public async Task CreateRoundAsync()
    {
        _oakLogId = await GetAssetIdAsync(_OAK_LOG_CODE);
        _cedarLogId = await GetAssetIdAsync(_CEDAR_LOG_CODE);

        await SaveAsync(new TurnQueue { GameId = _GAME_ID, QueueType = TurnQueueType.Campaign, CurrentRoundNumber = _CURRENT_ROUND });
    }

    [Test, Description("Only a standing settlement the player holds can be read, and anything else is not found so a rival's settlements are not revealed.")]
    public async Task ShouldAnswerOnlyForAStandingSettlementThePlayerHoldsAsync([Values] bool isHeld, [Values] bool isRazed)
    {
        await SeedSettlementAsync(ownerPlayerId: isHeld ? _playerId : _otherPlayerId, removedOnTurnId: isRazed ? 9 : null);

        ServiceResultStatus expected = isHeld && isRazed == false ? ServiceResultStatus.Success : ServiceResultStatus.NotFound;

        Assert.That((await HandleAsync()).StatusCode, Is.EqualTo(expected));
    }

    [Test, Description("An input is what reached a store, so what was lost for want of room is taken off and an asset wholly lost is not listed.")]
    public async Task ShouldReportWhatWasStoredRatherThanProducedAsync([Values(0, 4, 10)] long lost)
    {
        const long PRODUCED = 10;

        await SeedSettlementAsync();
        await SaveAsync(Production(_CURRENT_ROUND, _oakLogId, PRODUCED, lost));

        IEnumerable<long> stored = (await GetAsync()).Assets.Select(asset => asset.Quantities[^1]);

        Assert.That(stored, Is.EqualTo(lost < PRODUCED ? new[] { PRODUCED - lost } : []));
    }

    [Test, Description("The rounds start at the latest of the window, the game's first record and the founding, so no round is shown as zero that was never recorded.")]
    public async Task ShouldStartAtTheLatestOfTheWindowTheFirstRecordAndTheFoundingAsync([Values(10, 35, 45)] int firstRecorded, [Values(10, 35, 45)] int founded)
    {
        await SeedSettlementAsync(foundedOnRound: founded);
        await SaveAsync(Production(firstRecorded, _oakLogId, produced: 1, playerId: _otherPlayerId, settlementId: _OTHER_SETTLEMENT_ID));

        int windowStart = _CURRENT_ROUND - GetSettlementAssetInputsHandler.MAX_ROUNDS + 1;
        int expectedFirst = new[] { windowStart, firstRecorded, founded }.Max();

        Assert.That((await GetAsync()).RoundNumbers, Is.EqualTo(Enumerable.Range(expectedFirst, _CURRENT_ROUND - expectedFirst + 1)));
    }

    [Test, Description("Every asset has a figure for every round, zero where it has no record, so each lines up with the round numbers.")]
    public async Task ShouldFillRoundsWithoutARecordWithZeroAsync()
    {
        await SeedSettlementAsync();
        await SaveAsync(
            Production(_CURRENT_ROUND - 3, _oakLogId, produced: 8),
            Production(_CURRENT_ROUND - 1, _oakLogId, produced: 6),
            Production(_CURRENT_ROUND - 2, _cedarLogId, produced: 5));

        SettlementAssetInputs inputs = await GetAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(QuantitiesOf(inputs, _oakLogId), Is.EqualTo(new long[] { 8, 0, 6, 0 }));
            Assert.That(QuantitiesOf(inputs, _cedarLogId), Is.EqualTo(new long[] { 0, 5, 0, 0 }));
        }
    }

    [Test, Description("The page switches on the first few assets, so they come back by their total over the rounds rather than by any one round.")]
    public async Task ShouldListTheLargestTotalFirstAsync([Values] bool isOakLarger)
    {
        (int largerId, int smallerId) = isOakLarger ? (_oakLogId, _cedarLogId) : (_cedarLogId, _oakLogId);

        await SeedSettlementAsync();
        await SaveAsync(
            Production(_CURRENT_ROUND - 1, largerId, produced: 6),
            Production(_CURRENT_ROUND, largerId, produced: 6),
            Production(_CURRENT_ROUND, smallerId, produced: 10));

        Assert.That((await GetAsync()).Assets.Select(asset => asset.AssetId), Is.EqualTo(new[] { largerId, smallerId }));
    }

    [TestCase(true, false, Description = "Another of the player's settlements has its own graph.")]
    [TestCase(false, true, Description = "What a captured settlement harvested for its last owner is not this player's to see.")]
    public async Task ShouldLeaveOutOtherSettlementsAndOtherPlayersAsync(bool isOtherSettlement, bool isOtherPlayer)
    {
        await SeedSettlementAsync();
        await SaveAsync(Production(
            _CURRENT_ROUND,
            _oakLogId,
            produced: 10,
            playerId: isOtherPlayer ? _otherPlayerId : _playerId,
            settlementId: isOtherSettlement ? _OTHER_SETTLEMENT_ID : _SETTLEMENT_ID));

        Assert.That((await GetAsync()).Assets, Is.Empty);
    }

    private static IReadOnlyList<long> QuantitiesOf(SettlementAssetInputs inputs, int assetId)
    {
        ISettlementAssetInput asset = inputs.Assets.Single(input => input.AssetId == assetId);

        return asset.Quantities;
    }

    private async Task<SettlementAssetInputs> GetAsync()
    {
        ServiceResult<SettlementAssetInputs> result = await HandleAsync();

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        return result.SuccessValue!;
    }

    private Task<ServiceResult<SettlementAssetInputs>> HandleAsync()
    {
        var handler = new GetSettlementAssetInputsHandler(
            NullLogger<GetSettlementAssetInputsHandler>.Instance,
            DbFactory,
            new CampaignTurnService(NullLogger<CampaignTurnService>.Instance, DbFactory));

        return handler.Handle(new GetSettlementAssetInputsRequest(_GAME_ID, _playerId, _SETTLEMENT_ID), CancellationToken.None);
    }

    private PlayerAssetProduction Production(
        int roundNumber,
        int assetId,
        long produced,
        long lost = 0,
        int? playerId = null,
        int settlementId = _SETTLEMENT_ID)
    {
        return new PlayerAssetProduction
        {
            PlayerId = playerId ?? _playerId,
            RoundNumber = roundNumber,
            AssetId = assetId,
            SettlementId = settlementId,
            ProducedQuantity = ScaledAmount.FromWhole(produced).RawValue,
            LostQuantity = ScaledAmount.FromWhole(lost).RawValue
        };
    }

    private Task SeedSettlementAsync(int? ownerPlayerId = null, int? removedOnTurnId = null, int foundedOnRound = 1)
    {
        return SaveAsync(
            new StructureInstance
            {
                Id = _SETTLEMENT_ID,
                GameId = _GAME_ID,
                CampaignMapTileId = _SETTLEMENT_ID,
                StructureId = 1,
                SlotType = TileSlotType.Primary,
                OwnedByPlayerId = ownerPlayerId ?? _playerId,
                CreatedOnTurnId = 1,
                CompletedOnTurnId = 1,
                RemovedOnTurnId = removedOnTurnId
            },
            new Settlement
            {
                Id = _SETTLEMENT_ID,
                GameId = _GAME_ID,
                StructureInstanceId = _SETTLEMENT_ID,
                FoundingPlayerId = _playerId,
                Tier = SettlementTier.Village,
                FoundedOnRoundNumber = foundedOnRound,
                FoundedOnTurnId = 1
            });
    }

    private async Task SaveAsync(params object[] entities)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.AddRange(entities);
        await context.SaveChangesAsync();
    }
}
