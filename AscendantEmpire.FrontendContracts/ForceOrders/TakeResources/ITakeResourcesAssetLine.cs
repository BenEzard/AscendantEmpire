namespace AscendantEmpire.FrontendContracts.ForceOrders.TakeResources;

/// <summary>
/// One Asset an order moved, and how much of it.
/// </summary>
/// <remarks>
/// Used throughout the result for what arrived, what was handed over, what was discarded and what the tile could not supply, so the player is told about
/// each of those in the same shape.
/// </remarks>
public interface ITakeResourcesAssetLine
{
    int AssetId { get; }

    string AssetDisplayName { get; }

    /// <summary>
    /// How much of the Asset, in whole units, rounded down.
    /// </summary>
    /// <remarks>
    /// Whole rather than fractional, matching the asset ticker: the balance keeps thousandths so a part unit accumulates, but what the player is told is
    /// what they could spend.
    /// </remarks>
    int Amount { get; }
}
