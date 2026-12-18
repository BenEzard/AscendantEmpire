using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Enums.Assets;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.EndRound;

/// <summary>
/// Writes down how much of each Asset every Player holds as the Round ends.
/// </summary>
/// <remarks>
/// <para>
/// Once per Round rather than at the end of each Player's Turn, because a Settlement can be captured during somebody else's. Only settlement banks are counted:
/// what a Force carries is not the empire's stock until it is deposited.
/// </para>
/// <para>
/// <b>Safe to re-run.</b> The Round's rows are brought into line with what is held now, so a retried end-of-Round replaces them rather than adding to them.
/// </para>
/// </remarks>
internal class RecordAssetTotals(
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    ILogger<RecordAssetTotals> logger) : IEndCampaignRoundProcess
{
    public string ItemName => "Record Asset Totals";

    public int ExecutionOrder => (int)EndCampaignRoundProcessOrder.RecordAssetTotals;

    public async Task<string> ProcessAsync(TurnPipelineContextData context)
    {
        ArgumentNullException.ThrowIfNull(context);

        await using AscendantEmpireContext db = await dbFactory.CreateDbContextAsync();

        var holdings = await db.AssetBankBalances
            .Where(balance => balance.Bank.Kind == AssetBankKind.Settlement && balance.Bank.Player.GameId == context.GameId)
            .GroupBy(balance => new { balance.Bank.PlayerId, balance.AssetId })
            .Select(group => new
            {
                group.Key.PlayerId,
                group.Key.AssetId,
                Available = group.Sum(balance => balance.Quantity),
                Reserved = group.Sum(balance => balance.ReservedQuantity)
            })
            .Where(holding => holding.Available + holding.Reserved > 0)
            .ToListAsync();

        Dictionary<(int PlayerId, int AssetId), PlayerAssetRoundTotal> outdatedRows = await db.PlayerAssetRoundTotals
            .Where(row => row.RoundNumber == context.CurrentRoundNumber && row.Player.GameId == context.GameId)
            .ToDictionaryAsync(row => (row.PlayerId, row.AssetId));

        foreach (var holding in holdings)
        {
            if (outdatedRows.Remove((holding.PlayerId, holding.AssetId), out PlayerAssetRoundTotal? row) == false)
            {
                row = new PlayerAssetRoundTotal
                {
                    PlayerId = holding.PlayerId,
                    RoundNumber = context.CurrentRoundNumber,
                    AssetId = holding.AssetId
                };

                db.PlayerAssetRoundTotals.Add(row);
            }

            row.GrandTotalQuantity = holding.Available + holding.Reserved;
            row.TotalWithoutReservesQuantity = holding.Available;
        }

        // Whatever an earlier run of this Round wrote that is no longer held.
        db.PlayerAssetRoundTotals.RemoveRange(outdatedRows.Values);

        await db.SaveChangesAsync();

        logger.LogInformation(
            "Recorded {TotalCount} asset total(s) for Game Id {GameId} at the end of Round {RoundNumber}.",
            holdings.Count,
            context.GameId,
            context.CurrentRoundNumber);

        return string.Empty;
    }
}
