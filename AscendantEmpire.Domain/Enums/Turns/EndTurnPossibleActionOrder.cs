namespace AscendantEmpire.Domain.Enums.Turns;

/// <summary>
/// At the end of the Turn, we do checks to see if there is anything the Player has missed, which they might want to complete
/// before they end their Turn.
/// These are the possible actions that can be taken at the end of a turn, and the order in which they should be processed.
/// </summary>
public enum EndTurnPossibleActionOrder
{
    // Forces in peril, first because losing a Force outweighs anything else outstanding.
    ForcesInPeril = 9000,

    // Force Movements
    ForcesWithRemainingCampaignMovements = 10000,
    ForcesWithRemainingBattleMovements = 10050,

    // Technology
    AreWeResearchingSomething = 20000,

    // Diplomacy
    HaveAnyTradeDealsExpired = 30000,

    // Management


}
