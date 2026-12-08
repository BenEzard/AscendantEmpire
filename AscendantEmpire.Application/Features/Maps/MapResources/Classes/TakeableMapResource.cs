namespace AscendantEmpire.Application.Features.Maps.MapResources.Classes;

/// <summary>
/// One MapResource standing on a tile that a Force could take from, and what taking a unit of it gives.
/// </summary>
/// <remarks>
/// <para>
/// Flat, with no EF entity on it, because the context-action strategies that read it are pure synchronous functions - see
/// <c>IForceActionStrategy</c>. The handler that writes loads the instance itself.
/// </para>
/// <para>
/// Only an instance holding a quantity of its own reaches here. A Distribution or a stratified instance keeps its amount in child rows, so it has no
/// <c>Quantity</c> to take against, and neither kind is takeable yet - the same two <c>TileFoodStockReader</c> skips when it prices a tile's food.
/// </para>
/// </remarks>
/// <param name="EstimationFuzzyFactor">
/// The instance's own fuzzy range, or null for a type authored without one. Carried so a caller showing the player a quantity can show their own estimate of
/// it and say that is what it is; the true <paramref name="QuantityRaw"/> never leaves the server.
/// </param>
internal sealed record TakeableMapResource(
    int MapResourceInstanceId,
    int MapResourceTypeId,
    byte Slot,
    string DisplayName,
    string? IconPath,
    long QuantityRaw,
    decimal? EstimationFuzzyFactor,
    IReadOnlyCollection<TakeableMapResourceYield> Yields);

/// <summary>
/// One Asset a takeable MapResource gives, at the rate its type declares, and what carrying a unit of it costs.
/// </summary>
/// <remarks>
/// <para>
/// Only the Assets this Player actually receives: a yield their switches leave off never reaches here, and an instance left with no yield at all is not
/// takeable, since taking it would empty the tile for nothing.
/// </para>
/// <para>
/// <see cref="CarryingWeight"/> is never null here. An Asset whose catalogue row leaves it null cannot be carried at all, so its yield is dropped on the
/// way in - and a resource left with nothing carriable is not takeable, the same judgement as one left with no enabled yield.
/// </para>
/// </remarks>
internal sealed record TakeableMapResourceYield(
    int AssetId,
    string AssetDisplayName,
    string AssetIconPath,
    long AmountPerUnit,
    long CarryingWeight);
