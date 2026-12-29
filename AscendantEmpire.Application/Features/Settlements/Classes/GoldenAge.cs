namespace AscendantEmpire.Application.Features.Settlements.Classes;

/// <summary>
/// The population boom that follows a Player's first village: how long it runs, and what it gives.
/// </summary>
/// <remarks>
/// Worked out from the Round the village was completed in, so nothing counts down. See "Golden age" in <c>docs/design/settlements.md</c>.
/// </remarks>
internal static class GoldenAge
{
    internal const int LENGTH_IN_ROUNDS = 10;

    /// <summary>
    /// The growth cap while it runs, per thousand eligible healthy people, in every Settlement the Player holds.
    /// </summary>
    internal const int GROWTH_RATE_PER_THOUSAND = 60;

    /// <summary>
    /// The healthy people who join the first village each Round it is fed in full.
    /// </summary>
    internal const int NEWCOMERS_PER_ROUND = 5;

    /// <summary>
    /// Whether the golden age covers the given Round.
    /// </summary>
    /// <remarks>
    /// Its first Round is the one after completion, because a Settlement has no meal in the Round it is completed.
    /// </remarks>
    public static bool IsRunning(int villageCompletedOnRound, int roundNumber, int lengthInRounds = LENGTH_IN_ROUNDS)
    {
        int roundsSinceCompletion = roundNumber - villageCompletedOnRound;

        return roundsSinceCompletion >= 1 && roundsSinceCompletion <= lengthInRounds;
    }
}
