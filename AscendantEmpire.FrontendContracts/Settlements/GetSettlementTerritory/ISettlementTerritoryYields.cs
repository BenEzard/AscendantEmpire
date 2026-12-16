namespace AscendantEmpire.FrontendContracts.Settlements.GetSettlementTerritory;

/// <summary>
/// The Player's yield of every tile resource on one tile, in whole units. A null figure means the resource does not exist in the tile's biome.
/// </summary>
/// <remarks>
/// The same figures the tile toolbar shows for a tile in sight: the Player's own values with river bonuses added, and on wild land less what has been taken. Out of
/// sight nothing taken can be known, so the figures are the undepleted yield and <see cref="IsEstimated"/> says so.
/// </remarks>
public interface ISettlementTerritoryYields
{
    decimal? Forage { get; }

    decimal? Hunt { get; }

    decimal? Fish { get; }

    decimal? Fodder { get; }

    decimal? Wood { get; }

    decimal? Stone { get; }

    decimal? Bone { get; }

    /// <summary>Whether the food figures are the undepleted yield rather than what is really left, because the tile is wild and out of sight.</summary>
    bool IsEstimated { get; }
}
