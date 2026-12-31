using AscendantEmpire.Application.Features.ForceOrders.ContextActions;

namespace AscendantEmpire.Application.Features.ForceOrders.BattleActions;

/// <summary>
/// A Unit, or a piece of one, in a group that might be split.
/// </summary>
/// <param name="Name">What a refusal calls it.</param>
/// <param name="HasFormations">Whether formations can be cut from it, so that it can be split by itself.</param>
internal sealed record BattleSplitMember(string Name, long MovementRemainingRaw, bool HasFormations);

/// <summary>
/// When a deployed Force can be split, for both the battle map's toolbar and the split itself, so that the two always agree.
/// </summary>
internal static class BattleSplitRules
{
    /// <summary>What every Unit of the group pays, whether it moves or stays. One that moves pays for its step as well.</summary>
    internal const long COST_RAW = 1_000;

    internal const string NOT_YOUR_TURN_MESSAGE = "You can only split a force during your own battle turn.";
    internal const string NO_OPEN_TILE_MESSAGE = "None of this force can split off to any of the tiles around it.";

    /// <returns>Null when there is nothing to split, so the action is not offered at all.</returns>
    internal static ForceActionAvailability? Evaluate(IReadOnlyCollection<BattleSplitMember> members, bool isOwnTurn, bool hasOpenTile)
    {
        if (members.Count < 2 && !members.Any(member => member.HasFormations))
        {
            return null;
        }

        List<string> reasons = [];

        if (!isOwnTurn)
        {
            reasons.Add(NOT_YOUR_TURN_MESSAGE);
        }

        reasons.AddRange(members.Where(member => member.MovementRemainingRaw < COST_RAW).Select(member => $"{member.Name} needs 1 movement point to split."));

        if (!hasOpenTile)
        {
            reasons.Add(NO_OPEN_TILE_MESSAGE);
        }

        return ForceActionAvailability.Blocked(reasons);
    }
}
