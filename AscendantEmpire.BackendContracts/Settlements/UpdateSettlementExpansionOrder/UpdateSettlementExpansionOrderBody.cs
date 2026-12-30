namespace AscendantEmpire.BackendContracts.Settlements.UpdateSettlementExpansionOrder;

/// <summary>
/// The tiles a Settlement is to expand into, in order, after its own tile, and the tiles it must never work.
/// </summary>
/// <remarks>Only coordinates are sent: the numbers follow from the order, and the status is the server's to keep. A tile in neither list is left to the game.</remarks>
public record UpdateSettlementExpansionOrderBody
{
    public IReadOnlyCollection<ExpansionTileCoord>? Tiles { get; init; }

    public IReadOnlyCollection<ExpansionTileCoord>? ExcludedTiles { get; init; }
}

/// <summary>One tile of the order, by its world-map coordinate.</summary>
public record ExpansionTileCoord
{
    public int X { get; init; }
    public int Y { get; init; }
}
