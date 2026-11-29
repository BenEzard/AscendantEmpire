namespace AscendantEmpire.FrontendContracts.MapResources.GetPlayerMapResources;

/// <summary>
/// How much of one Asset a Distribution holds on a tile, as the Player who can see it is told.
/// </summary>
public interface IPlayerMapResourceAssetAmount
{
    /// <summary>
    /// Which Asset this is, resolved through <c>IPlayerMapResources.Assets</c>, which names it and says what to draw for it.
    /// </summary>
    int AssetId { get; }

    /// <summary>
    /// What this Player is shown in place of the true amount, in whole units.
    /// </summary>
    /// <remarks>
    /// An estimate, never the truth, and it may be a fraction of a unit. Whether so small a figure is worth drawing is the client's decision.
    /// </remarks>
    decimal EstimatedAmount { get; }
}
