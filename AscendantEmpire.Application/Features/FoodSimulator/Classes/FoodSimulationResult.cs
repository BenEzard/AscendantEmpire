using AscendantEmpire.Application.Helpers.ScaledNumerics;

namespace AscendantEmpire.Application.Features.FoodSimulator.Classes;

/// <summary>
/// How a food simulation ended.
/// </summary>
internal enum FoodSimulationOutcome
{
    /// <summary>The Rounds ran out before the village was finished.</summary>
    VillageNotFinished = 1,

    /// <summary>The village was finished, and still had people when the Rounds ran out.</summary>
    VillageFinished = 2,

    /// <summary>The Settler was too small to found a village on the Turn it was due to.</summary>
    TooFewToFound = 3,

    /// <summary>The Settler gave up on a village it had become too weak to finish.</summary>
    ConstructionAbandoned = 4,

    /// <summary>Everybody starved, whether as a Settler or in the village.</summary>
    Starved = 5
}

/// <summary>
/// What became of a scenario, and what happened in each Round of it.
/// </summary>
/// <param name="VillageFinishedOnRound">The Round the village was finished in, or <see langword="null"/> where it never was.</param>
/// <param name="Rounds">Each Round played, in order. A run that ends early has no rows after the Round it ended in.</param>
internal sealed record FoodSimulationResult(FoodSimulationOutcome Outcome, int? VillageFinishedOnRound, IReadOnlyList<FoodSimulationRound> Rounds);

/// <summary>
/// One scenario played with the game's current values and with a trial's.
/// </summary>
internal sealed record FoodSimulationComparison(FoodSimulationResult Current, FoodSimulationResult Trial);

/// <summary>
/// One Round of a food simulation, with the people and the food as they stand at its end.
/// </summary>
/// <remarks>
/// All food is in rations, so that different Assets can be added together.
/// </remarks>
internal sealed record FoodSimulationRound
{
    public required int RoundNumber { get; init; }

    public int Healthy { get; init; }

    /// <summary>The Settler's injured, or the village's sick.</summary>
    public int Injured { get; init; }

    public int Deaths { get; init; }
    public int Births { get; init; }

    /// <summary>The injured or sick who recovered.</summary>
    public int Healed { get; init; }

    /// <summary>The newcomers a golden age brought.</summary>
    public int Joined { get; init; }

    public ScaledAmount FoodEaten { get; init; }

    /// <summary>What the village harvested, including anything it had no room for. A Settler's foraging is only counted as eaten.</summary>
    public ScaledAmount FoodProduced { get; init; }

    /// <summary>What the village harvested and had no room to store.</summary>
    public ScaledAmount FoodWasted { get; init; }

    /// <summary>The food the Settler carries, or the village has banked.</summary>
    public ScaledAmount FoodHeld { get; init; }

    /// <summary>What the harvest left over once the people were fed, which decides births. <see langword="null"/> in a Round with no village meal.</summary>
    public ScaledAmount? Surplus { get; init; }

    public long SpareWorkers { get; init; }
    public int TilesWorked { get; init; }

    /// <summary>The build points done on the village.</summary>
    public ScaledAmount BuildProgress { get; init; }
}
