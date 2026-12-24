using AscendantEmpire.FrontendContracts.Turns.EndCampaignTurnOrder;

namespace AscendantEmpire.FrontendContracts.Turns.EndBattleTurn;

public interface IEndBattleTurnOutcome
{
    /// <summary>
    /// Whether the battle Turn actually ended. False is a normal answer: the Turn is still running and <see cref="PossibleActions"/> says why.
    /// </summary>
    bool TurnEnded { get; }

    /// <summary>
    /// The caller's Forces on this Battle that can still move. Always empty once the Turn has ended.
    /// </summary>
    IReadOnlyCollection<IPossibleAction> PossibleActions { get; }
}
