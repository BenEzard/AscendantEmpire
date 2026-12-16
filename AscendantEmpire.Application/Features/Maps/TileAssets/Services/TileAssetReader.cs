using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.TileAssets.Classes;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Maps.TileAssets.Services;

/// <inheritdoc cref="ITileAssetReader" />
/// <remarks>
/// Query syntax for the join: a pile carries no navigation to its Asset, so this is a genuine join between tables rather than a projection through a mapped
/// relationship.
/// </remarks>
internal sealed class TileAssetReader : ITileAssetReader
{
    public async Task<IReadOnlyDictionary<int, IReadOnlyCollection<TileAssetPile>>> GetForTilesAsync(
        AscendantEmpireContext context,
        int gameId,
        IReadOnlyCollection<int> campaignMapIds,
        CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(campaignMapIds);

        if (campaignMapIds.Count == 0)
        {
            return new Dictionary<int, IReadOnlyCollection<TileAssetPile>>();
        }

        List<TileAssetPile> piles = await (
            from pile in context.TileAssets.AsNoTracking()
            join asset in context.Assets on pile.AssetId equals asset.Id
            where pile.GameId == gameId && campaignMapIds.Contains(pile.CampaignMapId)
            orderby pile.CampaignMapId, pile.AssetId
            select new TileAssetPile(pile.CampaignMapId, pile.AssetId, asset.DisplayName, asset.IconPath, pile.Quantity, asset.CarryingWeight ?? 0))
            .ToListAsync(cancelToken);

        return piles
            .GroupBy(pile => pile.CampaignMapId)
            .ToDictionary(tile => tile.Key, tile => (IReadOnlyCollection<TileAssetPile>)[.. tile]);
    }
}
