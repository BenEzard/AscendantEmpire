namespace AscendantEmpire.Application.Features.Maps.TileAssets.Classes;

/// <summary>
/// One pile of a dropped Asset on a tile, with the catalogue values a dialog or a tile needs to show it.
/// </summary>
/// <param name="QuantityRaw">Raw fixed-point, and always a whole number of units.</param>
/// <param name="CarryingWeightRaw">Zero for an Asset with no Carrying Weight, which no Force could have dropped in the first place.</param>
internal sealed record TileAssetPile(int CampaignMapId, int AssetId, string AssetDisplayName, string AssetIconPath, long QuantityRaw, long CarryingWeightRaw);
