using AscendantEmpire.Application.Features.Maps.MapResources.Classes;

namespace AscendantEmpire.Application.Features.Maps.TileAssets.Classes;

/// <summary>
/// What a Manage Cargo order put down on one tile, and what the tile is, so the drop can be routed.
/// </summary>
/// <param name="OwnedBySettlementId">The Settlement whose territory the tile is, if any. Whether it is the dropper's own is the drop service's to check.</param>
/// <param name="RoundNumber">The Round the drop is made in, which a pile's expiry is measured from.</param>
/// <param name="Takeable">The tile's MapResources as the dropping Player could take from them, which are the only ones a drop can be returned to.</param>
/// <param name="DroppedRawByAssetId">Raw fixed-point per Asset, which may carry a fraction of a unit.</param>
internal sealed record TileAssetDrop(
    int GameId,
    int PlayerId,
    int CampaignMapId,
    int? OwnedBySettlementId,
    int RoundNumber,
    IReadOnlyCollection<TakeableMapResource> Takeable,
    IReadOnlyDictionary<int, long> DroppedRawByAssetId);

/// <summary>
/// Where each dropped Asset ended up, raw fixed-point per Asset. An Asset can appear in more than one when a bank filled partway.
/// </summary>
/// <remarks>The fraction of a unit a pile cannot hold appears in none of them: it is discarded.</remarks>
internal sealed record TileAssetDropOutcome(
    IReadOnlyDictionary<int, long> BankedRawByAssetId,
    IReadOnlyDictionary<int, long> ReturnedRawByAssetId,
    IReadOnlyDictionary<int, long> PiledRawByAssetId);
