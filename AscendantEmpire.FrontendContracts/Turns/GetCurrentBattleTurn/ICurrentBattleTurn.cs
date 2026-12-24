namespace AscendantEmpire.FrontendContracts.Turns.GetCurrentBattleTurn;

/// <summary>
/// Whose Turn it is on a Battle, as one of the Players fighting it may see it.
/// </summary>
public interface ICurrentBattleTurn
{
    int BattleId { get; }

    /// <summary>The Player taking the Turn.</summary>
    int PlayerId { get; }

    /// <summary>That Player's faction, masked when the caller has not met them.</summary>
    string FactionName { get; }

    int TurnOrder { get; }

    /// <summary>The Battle's own Round, which starts at 1 and is not the campaign Round.</summary>
    int RoundNumber { get; }

    bool IsYourTurn { get; }
}
