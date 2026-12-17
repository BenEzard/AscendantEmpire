using AscendantEmpire.Domain.Enums.Settlements;

namespace AscendantEmpire.FrontendContracts.Settlements.GetSettlementExpansionOrder;

/// <summary>One numbered tile of a Settlement's expansion order.</summary>
public interface ISettlementExpansionTile
{
    /// <summary>The tile's world-map coordinate.</summary>
    int X { get; }

    int Y { get; }

    /// <summary>Where the tile falls in the order, from 1.</summary>
    int Order { get; }

    /// <summary>Whether the Settlement is harvesting the tile yet. Not read by the harvest until growth is built.</summary>
    SettlementExpansionStatus Status { get; }
}
