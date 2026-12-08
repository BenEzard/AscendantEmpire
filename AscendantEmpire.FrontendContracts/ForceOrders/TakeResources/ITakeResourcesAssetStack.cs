namespace AscendantEmpire.FrontendContracts.ForceOrders.TakeResources;

/// <summary>
/// A quantity of one Asset the take-resources dialog can move, whether it is lying on the tile or already in a hold.
/// </summary>
/// <remarks>
/// Carries the Asset's presentation and its weight alongside the quantity, because the dialog prices every drag itself: a Force's free capacity is a weight
/// and the answer the player sees is a count of units, so the conversion needs the weight on the stack rather than a second lookup.
/// </remarks>
public interface ITakeResourcesAssetStack
{
    int AssetId { get; }

    string AssetDisplayName { get; }

    /// <summary>The Asset's catalogue icon, for the tile the dialog draws it as.</summary>
    string IconPath { get; }

    /// <summary>
    /// How much of the Asset, in whole units, rounded down.
    /// </summary>
    /// <remarks>
    /// Whole rather than fractional, matching the asset ticker: a balance keeps thousandths so a part unit accumulates, but what the player is offered is
    /// what they could actually carry away.
    /// </remarks>
    int Quantity { get; }

    /// <summary>
    /// What one unit of this Asset costs a Force's Carrying Capacity.
    /// </summary>
    /// <remarks>Zero is weightless rather than uncarryable: an Asset that cannot be carried at all never reaches the dialog.</remarks>
    decimal CarryingWeight { get; }
}
