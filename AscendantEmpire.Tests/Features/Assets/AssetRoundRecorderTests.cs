using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Entities.Assets;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Tests.Features.Assets;

/// <summary>
/// Tests for <see cref="AssetRoundRecorder"/>: what one Round's production and usage rows add up to.
/// </summary>
/// <remarks>See <see cref="AssetBankTestBase"/> for the tier and the seeded fixture.</remarks>
[TestFixture]
internal class AssetRoundRecorderTests : AssetBankTestBase
{
    private const int _SETTLEMENT_ID = 41;
    private const int _SECOND_SETTLEMENT_ID = 42;
    private const int _ROUND_NUMBER = 3;

    private readonly AssetRoundRecorder _recorder = new();

    private int _assetId;

    [SetUp]
    public async Task ReadAssetAsync()
    {
        _assetId = await GetAssetIdAsync(_OAK_LOG_CODE);
    }

    [Test, Description("Production is kept apart by settlement, so the player can see where an asset came from.")]
    public async Task ShouldAddOneProductionRowPerSettlementAsync()
    {
        await RecordProductionAsync(_SETTLEMENT_ID, produced: 40, lost: 0);
        await RecordProductionAsync(_SECOND_SETTLEMENT_ID, produced: 30, lost: 0);

        List<PlayerAssetProduction> rows = await ReadProductionAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(rows.Select(row => row.SettlementId), Is.EqualTo(new[] { _SETTLEMENT_ID, _SECOND_SETTLEMENT_ID }));
            Assert.That(rows.Select(row => row.ProducedQuantity), Is.EqualTo(new[] { Raw(40), Raw(30) }));
        }
    }

    [Test, Description("A Round harvested twice banks twice, so the record has to add up with it rather than fail on a duplicate key.")]
    public async Task ShouldAddToTheProductionRowWhenTheRoundIsHarvestedAgainAsync()
    {
        await RecordProductionAsync(_SETTLEMENT_ID, produced: 40, lost: 5);
        await RecordProductionAsync(_SETTLEMENT_ID, produced: 40, lost: 5);

        PlayerAssetProduction row = (await ReadProductionAsync()).Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(row.ProducedQuantity, Is.EqualTo(Raw(80)));
            Assert.That(row.LostQuantity, Is.EqualTo(Raw(10)));
        }
    }

    [Test, Description("Two costs paid in one unit of work share a row, though a query would not see the first of them yet.")]
    public async Task ShouldAddToTheUsageRowWhenItIsNotYetSavedAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        await _recorder.AddUsageAsync(context, _playerId, _ROUND_NUMBER, _assetId, ScaledAmount.FromWhole(4));
        await _recorder.AddUsageAsync(context, _playerId, _ROUND_NUMBER, _assetId, ScaledAmount.FromWhole(6));
        await context.SaveChangesAsync();

        Assert.That((await ReadUsageAsync()).Single().UsedQuantity, Is.EqualTo(Raw(10)));
    }

    [Test, Description("Costs paid at different moments of a Round add up to one figure, so nothing has to summarise them when it ends.")]
    public async Task ShouldAddToTheUsageRowWhenItIsAlreadySavedAsync()
    {
        await RecordUsageAsync(_ROUND_NUMBER, used: 4);
        await RecordUsageAsync(_ROUND_NUMBER, used: 6);

        Assert.That((await ReadUsageAsync()).Single().UsedQuantity, Is.EqualTo(Raw(10)));
    }

    [Test, Description("Each Round keeps its own row, because the history is what the records are for.")]
    public async Task ShouldKeepRoundsApartAsync()
    {
        await RecordUsageAsync(_ROUND_NUMBER, used: 4);
        await RecordUsageAsync(_ROUND_NUMBER + 1, used: 6);

        Assert.That((await ReadUsageAsync()).Select(row => row.UsedQuantity), Is.EqualTo(new[] { Raw(4), Raw(6) }));
    }

    [Test, Description("No row means zero, so an amount of nothing writes none.")]
    public async Task ShouldWriteNothingWhenTheAmountIsZeroAsync()
    {
        await RecordProductionAsync(_SETTLEMENT_ID, produced: 0, lost: 0);
        await RecordUsageAsync(_ROUND_NUMBER, used: 0);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await ReadProductionAsync(), Is.Empty);
            Assert.That(await ReadUsageAsync(), Is.Empty);
        }
    }

    private static long Raw(long whole) => ScaledAmount.FromWhole(whole).RawValue;

    private async Task RecordProductionAsync(int settlementId, int produced, int lost)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        await _recorder.AddProductionAsync(
            context, _playerId, _ROUND_NUMBER, settlementId, _assetId, produced: ScaledAmount.FromWhole(produced), lost: ScaledAmount.FromWhole(lost));

        await context.SaveChangesAsync();
    }

    private async Task RecordUsageAsync(int roundNumber, int used)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        await _recorder.AddUsageAsync(context, _playerId, roundNumber, _assetId, ScaledAmount.FromWhole(used));
        await context.SaveChangesAsync();
    }

    private async Task<List<PlayerAssetProduction>> ReadProductionAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.PlayerAssetProductions.OrderBy(row => row.SettlementId).ToListAsync();
    }

    private async Task<List<PlayerAssetUsage>> ReadUsageAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.PlayerAssetUsages.OrderBy(row => row.RoundNumber).ToListAsync();
    }
}
