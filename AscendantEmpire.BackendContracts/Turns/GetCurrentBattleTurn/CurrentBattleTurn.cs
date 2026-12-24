using AscendantEmpire.FrontendContracts.Turns.GetCurrentBattleTurn;

namespace AscendantEmpire.BackendContracts.Turns.GetCurrentBattleTurn;

public record CurrentBattleTurn : ICurrentBattleTurn
{
    public required int BattleId { get; init; }
    public required int PlayerId { get; init; }
    public required string FactionName { get; init; }
    public required int TurnOrder { get; init; }
    public required int RoundNumber { get; init; }
    public required bool IsYourTurn { get; init; }
}
