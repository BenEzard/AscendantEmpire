using AscendantEmpire.Domain.Enums.FoodSimulator;

namespace AscendantEmpire.FrontendContracts.FoodSimulator.CompareFoodSimulation;

/// <summary>
/// One scenario played with the game's current values and with a trial's.
/// </summary>
public interface IFoodSimulationComparisonResult
{
    IFoodSimulationRunResult Current { get; }
    IFoodSimulationRunResult Trial { get; }
}

/// <summary>
/// What became of one run.
/// </summary>
public interface IFoodSimulationRunResult
{
    FoodSimulationOutcome Outcome { get; }

    /// <summary>The Round the village was finished in, or null where it never was.</summary>
    int? VillageFinishedOnRound { get; }

    /// <summary>Each Round played, in order. A run that ends early has no rows after that.</summary>
    IReadOnlyCollection<IFoodSimulationRoundResult> Rounds { get; }
}

/// <summary>
/// One Round of a run, with the people and the food as they stand at its end. All food is in rations.
/// </summary>
public interface IFoodSimulationRoundResult
{
    int RoundNumber { get; }
    int Healthy { get; }

    /// <summary>The Settler's injured, or the village's sick.</summary>
    int Injured { get; }

    int Deaths { get; }
    int Births { get; }
    int Healed { get; }

    /// <summary>The newcomers a golden age brought.</summary>
    int Joined { get; }

    decimal FoodEaten { get; }

    /// <summary>What the village harvested, including anything it had no room for.</summary>
    decimal FoodProduced { get; }

    decimal FoodWasted { get; }

    /// <summary>The food the Settler carries, or the village has banked.</summary>
    decimal FoodHeld { get; }

    /// <summary>What the harvest left over once the people were fed. Null in a Round with no village meal.</summary>
    decimal? Surplus { get; }

    long SpareWorkers { get; }
    int TilesWorked { get; }

    /// <summary>The build points done on the village.</summary>
    decimal BuildProgress { get; }
}
