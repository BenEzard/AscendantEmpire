using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.EndRound;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Enums.Turns;
using AscendantEmpire.Tests.Features.Assets;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AscendantEmpire.Tests.Features.Turns.Services.TurnPipeline;

/// <summary>
/// Tests for <see cref="RecordAssetTotals"/>: what each Player is recorded as holding when a Round ends.
/// </summary>
/// <remarks>See <see cref="AssetBankTestBase"/> for the tier and the seeded fixture.</remarks>
[TestFixture]
internal class RecordAssetTotalsTests : AssetBankTestBase
{
    private const int _SETTLEMENT_ID = 41;
    private const int _SECOND_SETTLEMENT_ID = 42;
    private const int _UNIT_INSTANCE_ID = 9;
    private const int _OTHER_GAME_ID = 2;
    private const int _ROUND_NUMBER = 3;

    private RecordAssetTotals _process = null!;

    [SetUp]
    public void CreateProcess()
    {
        _process = new RecordAssetTotals(NullLogger<RecordAssetTotals>.Instance);
    }

    [Test, Description("The total is the Player's, so stock in settlements that cannot reach each other is still added together.")]
    public async Task ShouldSumEverySettlementThePlayerHoldsAsync()
    {
        await CreateBankAsync(_playerId, _SETTLEMENT_ID, new Dictionary<string, long> { [_OAK_LOG_CODE] = 10 });
        await CreateBankAsync(_playerId, _SECOND_SETTLEMENT_ID, new Dictionary<string, long> { [_OAK_LOG_CODE] = 5 });

        await RecordAsync(_ROUND_NUMBER);

        AssertTotals((await ReadTotalsAsync(_ROUND_NUMBER)).Single(), _playerId, grandTotal: 15, withoutReserves: 15);
    }

    [Test, Description("The two totals differ by exactly what is in strategic reserve, so the reserve can be read off them.")]
    public async Task ShouldCountReservesInTheGrandTotalOnlyAsync()
    {
        await CreateBankAsync(
            _playerId,
            _SETTLEMENT_ID,
            new Dictionary<string, long> { [_OAK_LOG_CODE] = 10 },
            reserves: new Dictionary<string, long> { [_OAK_LOG_CODE] = 100 });

        await RecordAsync(_ROUND_NUMBER);

        AssertTotals((await ReadTotalsAsync(_ROUND_NUMBER)).Single(), _playerId, grandTotal: 110, withoutReserves: 10);
    }

    [Test, Description("An asset held only in reserve is still held, so it must not vanish from the history when the spendable stock runs out.")]
    public async Task ShouldRecordAnAssetHeldOnlyInReserveAsync()
    {
        await CreateBankAsync(
            _playerId,
            _SETTLEMENT_ID,
            new Dictionary<string, long>(),
            reserves: new Dictionary<string, long> { [_OAK_LOG_CODE] = 100 });

        await RecordAsync(_ROUND_NUMBER);

        AssertTotals((await ReadTotalsAsync(_ROUND_NUMBER)).Single(), _playerId, grandTotal: 100, withoutReserves: 0);
    }

    [Test, Description("What a Force carries is not the empire's stock until it is deposited, so it is in neither total.")]
    public async Task ShouldLeaveOutWhatForcesCarryAsync()
    {
        await CreateUnitBankAsync(_playerId, _UNIT_INSTANCE_ID, new Dictionary<string, long> { [_OAK_LOG_CODE] = 7 });

        await RecordAsync(_ROUND_NUMBER);

        Assert.That(await ReadTotalsAsync(_ROUND_NUMBER), Is.Empty);
    }

    [Test, Description("A capture moves the stock to its new owner from that Round on and leaves earlier Rounds alone, which is what shows it as a jump.")]
    public async Task ShouldMoveACapturedSettlementsStockToItsNewOwnerAsync()
    {
        int assetBankId = await CreateBankAsync(_playerId, _SETTLEMENT_ID, new Dictionary<string, long> { [_OAK_LOG_CODE] = 10 });

        await RecordAsync(_ROUND_NUMBER);
        await CaptureAsync(assetBankId, _otherPlayerId);
        await RecordAsync(_ROUND_NUMBER + 1);

        AssertTotals((await ReadTotalsAsync(_ROUND_NUMBER)).Single(), _playerId, grandTotal: 10, withoutReserves: 10);
        AssertTotals((await ReadTotalsAsync(_ROUND_NUMBER + 1)).Single(), _otherPlayerId, grandTotal: 10, withoutReserves: 10);
    }

    [Test, Description("Ending a Round can be retried, so a second run replaces the Round's figures, dropping an asset no longer held, rather than failing or adding to them.")]
    public async Task ShouldReplaceTheRoundsRowsWhenItRunsAgainAsync()
    {
        int assetBankId = await CreateBankAsync(_playerId, _SETTLEMENT_ID, new Dictionary<string, long> { [_OAK_LOG_CODE] = 10, [_CEDAR_LOG_CODE] = 5 });

        await RecordAsync(_ROUND_NUMBER);
        await ReplaceStockWithOakAsync(assetBankId, whole: 8);
        await RecordAsync(_ROUND_NUMBER);

        AssertTotals((await ReadTotalsAsync(_ROUND_NUMBER)).Single(), _playerId, grandTotal: 8, withoutReserves: 8);
    }

    [Test, Description("A Game where nobody has settled yet has nothing to record, and its Round still ends.")]
    public async Task ShouldRecordNothingWhenThePlayerHasNoSettlementsAsync()
    {
        await RecordAsync(_ROUND_NUMBER);

        Assert.That(await ReadTotalsAsync(_ROUND_NUMBER), Is.Empty);
    }

    [Test, Description("A Round belongs to one Game, so ending it records nothing for a Player of another.")]
    public async Task ShouldLeaveOtherGamesAloneAsync()
    {
        await CreateBankAsync(_otherPlayerId, _SETTLEMENT_ID, new Dictionary<string, long> { [_OAK_LOG_CODE] = 10 });
        await MoveToOtherGameAsync(_otherPlayerId);

        await RecordAsync(_ROUND_NUMBER);

        Assert.That(await ReadTotalsAsync(_ROUND_NUMBER), Is.Empty);
    }

    private static void AssertTotals(PlayerAssetRoundTotal row, int playerId, long grandTotal, long withoutReserves)
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(row.PlayerId, Is.EqualTo(playerId));
            Assert.That(row.GrandTotalQuantity, Is.EqualTo(ScaledAmount.FromWhole(grandTotal).RawValue));
            Assert.That(row.TotalWithoutReservesQuantity, Is.EqualTo(ScaledAmount.FromWhole(withoutReserves).RawValue));
        }
    }

    private async Task RecordAsync(int roundNumber)
    {
        string error = await _process.ProcessAsync(new TurnPipelineContextData(TurnPipelineType.EndCampaignRound, _GAME_ID, roundNumber) { SharedDbContext = OpenCallersContext() });

        Assert.That(error, Is.Empty);
    }

    private async Task<List<PlayerAssetRoundTotal>> ReadTotalsAsync(int roundNumber)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.PlayerAssetRoundTotals.Where(row => row.RoundNumber == roundNumber).ToListAsync();
    }

    private async Task CaptureAsync(int assetBankId, int newOwnerPlayerId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        AssetBank bank = await context.AssetBanks.SingleAsync(row => row.Id == assetBankId);
        bank.PlayerId = newOwnerPlayerId;

        await context.SaveChangesAsync();
    }

    private async Task ReplaceStockWithOakAsync(int assetBankId, long whole)
    {
        int oakId = await GetAssetIdAsync(_OAK_LOG_CODE);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        List<AssetBankBalance> balances = await context.AssetBankBalances.Where(row => row.AssetBankId == assetBankId).ToListAsync();

        balances.Single(row => row.AssetId == oakId).Quantity = ScaledAmount.FromWhole(whole).RawValue;
        context.AssetBankBalances.RemoveRange(balances.Where(row => row.AssetId != oakId));

        await context.SaveChangesAsync();
    }

    private async Task MoveToOtherGameAsync(int playerId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        (await context.Players.SingleAsync(row => row.Id == playerId)).GameId = _OTHER_GAME_ID;

        await context.SaveChangesAsync();
    }
}
