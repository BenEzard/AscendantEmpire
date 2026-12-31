using AscendantEmpire.Application.Helpers.Randomness;
using AscendantEmpire.Application.Helpers.ScaledNumerics;

namespace AscendantEmpire.Application.Features.Settlements.Classes;

/// <summary>
/// How much of a Player's maximum yield bonus a harvest gets, and what that adds to it.
/// </summary>
/// <remarks>
/// A share of the maximum is rolled rather than the bonus itself, because the maximum can differ from tile to tile by Biome and Geography while the roll is one
/// per Player, MapResourceType and Round.
/// </remarks>
internal static class PatchYieldBonusRules
{
    /// <summary>
    /// The share an even roll comes to over many Rounds, for anything that must not depend on luck.
    /// </summary>
    public const decimal AVERAGE_SHARE = 0.5m;

    /// <summary>
    /// The share of the maximum bonus, from 0 to 1, a Player's Settlements get from every patch of one MapResourceType this Round.
    /// </summary>
    public static decimal RollShare(long gameSeed, int roundNumber, int playerId, int mapResourceTypeId)
    {
        return (decimal)GameRandom.Create(gameSeed, RandomPurpose.MapResourceYieldBonus, roundNumber, playerId, mapResourceTypeId).NextDouble();
    }

    /// <summary>
    /// An amount harvested with its share of the maximum bonus added, rounded down.
    /// </summary>
    public static long Apply(long amountRaw, ScaledPercent maximumBonus, decimal share)
    {
        return amountRaw + (long)(amountRaw * share * maximumBonus.RawValue / ScaledPercent.Scale);
    }
}
