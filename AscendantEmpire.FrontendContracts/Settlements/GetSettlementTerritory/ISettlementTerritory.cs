namespace AscendantEmpire.FrontendContracts.Settlements.GetSettlementTerritory;

/// <summary>
/// The tiles one Settlement owns, with the ring of tiles around them that it could one day take, as its owner is entitled to see them.
/// </summary>
/// <remarks>
/// Territory tiles are the Player's own, so they always come back in full. Ring tiles follow the campaign map's fog rules: blank where never explored, remembered
/// terrain and undepleted yields where explored but out of sight, and the full picture where in sight.
/// </remarks>
public interface ISettlementTerritory
{
    int SettlementId { get; }

    /// <summary>The tile the Settlement stands on, which every tile's offset is measured from.</summary>
    int OriginX { get; }

    int OriginY { get; }

    IReadOnlyCollection<ISettlementTerritoryTile> Tiles { get; }
}
