using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Entities.Assets;

namespace AscendantEmpire.Application.Features.Assets.Services;

/// <inheritdoc cref="IAssetRoundRecorder" />
/// <remarks>
/// Rows are found with <c>FindAsync</c>, which answers from the change tracker first, so a row staged earlier in the same unit of work is added to rather than
/// inserted twice.
/// </remarks>
internal sealed class AssetRoundRecorder : IAssetRoundRecorder
{
    public async Task AddProductionAsync(
        AscendantEmpireContext context,
        int playerId,
        int roundNumber,
        int settlementId,
        int assetId,
        ScaledAmount produced,
        ScaledAmount lost,
        CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (produced <= ScaledAmount.Zero)
        {
            return;
        }

        // The key values go in the order the entity's key is declared in.
        PlayerAssetProduction? row = await context.PlayerAssetProductions.FindAsync([playerId, roundNumber, assetId, settlementId], cancelToken);

        if (row is null)
        {
            row = new PlayerAssetProduction
            {
                PlayerId = playerId,
                RoundNumber = roundNumber,
                AssetId = assetId,
                SettlementId = settlementId
            };

            context.PlayerAssetProductions.Add(row);
        }

        row.ProducedQuantity += produced.RawValue;
        row.LostQuantity += lost.RawValue;
    }

    public async Task AddUsageAsync(
        AscendantEmpireContext context,
        int playerId,
        int roundNumber,
        int assetId,
        ScaledAmount used,
        CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (used <= ScaledAmount.Zero)
        {
            return;
        }

        PlayerAssetUsage? row = await context.PlayerAssetUsages.FindAsync([playerId, roundNumber, assetId], cancelToken);

        if (row is null)
        {
            row = new PlayerAssetUsage
            {
                PlayerId = playerId,
                RoundNumber = roundNumber,
                AssetId = assetId
            };

            context.PlayerAssetUsages.Add(row);
        }

        row.UsedQuantity += used.RawValue;
    }
}
