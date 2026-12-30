using AscendantEmpire.Domain.Enums.Settlements;

namespace AscendantEmpire.FrontendContracts.Settlements.GetSettlementExpansionOrder;

/// <summary>One tile of a Settlement's expansion order.</summary>
public interface ISettlementExpansionTile
{
    /// <summary>The tile's world-map coordinate.</summary>
    int X { get; }

    int Y { get; }

    /// <summary>Where the tile falls in the order, from 1, or null for an Excluded tile.</summary>
    int? Order { get; }

    /// <summary>How fully the last harvest staffed the tile.</summary>
    SettlementExpansionStatus Status { get; }

    /// <summary>Who chose the tile, or that it is never to be worked.</summary>
    SettlementTileSelection Selection { get; }
}
