using AscendantEmpire.Domain.Enums.FoodSimulator;
using AscendantEmpire.FrontendContracts.FoodSimulator.CompareFoodSimulation;

namespace AscendantEmpire.BackendContracts.FoodSimulator.CompareFoodSimulation;

/// <inheritdoc cref="IFoodSimulationComparisonResult" />
public record FoodSimulationComparisonResult(IFoodSimulationRunResult Current, IFoodSimulationRunResult Trial) : IFoodSimulationComparisonResult;

/// <inheritdoc cref="IFoodSimulationRunResult" />
public record FoodSimulationRunResult : IFoodSimulationRunResult
{
    public required FoodSimulationOutcome Outcome { get; init; }
    public required int? VillageFinishedOnRound { get; init; }
    public required IReadOnlyCollection<IFoodSimulationRoundResult> Rounds { get; init; }
}

/// <inheritdoc cref="IFoodSimulationRoundResult" />
public record FoodSimulationRoundResult : IFoodSimulationRoundResult
{
    public required int RoundNumber { get; init; }
    public required int Healthy { get; init; }
    public required int Injured { get; init; }
    public required int Deaths { get; init; }
    public required int Births { get; init; }
    public required int Healed { get; init; }
    public required int Joined { get; init; }
    public required decimal FoodEaten { get; init; }
    public required decimal FoodProduced { get; init; }
    public required decimal FoodWasted { get; init; }
    public required decimal FoodHeld { get; init; }
    public required decimal? Surplus { get; init; }
    public required long SpareWorkers { get; init; }
    public required int TilesWorked { get; init; }
    public required decimal BuildProgress { get; init; }
}
