namespace AscendantEmpire.Application.Features.Units.Classes;

/// <summary>
/// How many of the injured recover in a Round without medical supplies, by where they are.
/// </summary>
/// <remarks>
/// Always rounded up, so anywhere that heals at all heals at least one of the injured.
/// </remarks>
internal static class NaturalHealing
{
    public const decimal OWN_SETTLEMENT_RATE = 0.05m;
    public const decimal OWN_TILE_RATE = 0.025m;
    public const decimal UNOWNED_TILE_RATE = 0.01m;
    public const decimal OTHER_PLAYERS_TILE_RATE = 0m;

    /// <summary>
    /// The share of a Force's injured that recover on the tile it stands on.
    /// </summary>
    public static decimal GetForceHealingRate(int playerId, int? tileOwnerPlayerId, bool isInOwnSettlement)
    {
        if (isInOwnSettlement)
        {
            return OWN_SETTLEMENT_RATE;
        }

        if (tileOwnerPlayerId is null)
        {
            return UNOWNED_TILE_RATE;
        }

        return tileOwnerPlayerId == playerId ? OWN_TILE_RATE : OTHER_PLAYERS_TILE_RATE;
    }

    public static int CalculateHealed(int injuredCount, decimal rate)
    {
        return (int)Math.Ceiling(injuredCount * rate);
    }
}
