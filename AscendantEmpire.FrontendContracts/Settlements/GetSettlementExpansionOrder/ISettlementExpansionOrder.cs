namespace AscendantEmpire.FrontendContracts.Settlements.GetSettlementExpansionOrder;

/// <summary>
/// The order a Settlement expands into its territory, for the Territory page's Expansion Plans.
/// </summary>
/// <remarks>The Settlement's own tile is always first. A tile the Settlement no longer owns is left out and the numbers closed up.</remarks>
public interface ISettlementExpansionOrder
{
    int SettlementId { get; }

    /// <summary>The numbered tiles, in order.</summary>
    IReadOnlyCollection<ISettlementExpansionTile> Tiles { get; }
}
