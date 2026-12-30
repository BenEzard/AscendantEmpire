namespace AscendantEmpire.Domain.Enums.FoodSimulator;

/// <summary>
/// How a food simulation ended.
/// </summary>
public enum FoodSimulationOutcome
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
