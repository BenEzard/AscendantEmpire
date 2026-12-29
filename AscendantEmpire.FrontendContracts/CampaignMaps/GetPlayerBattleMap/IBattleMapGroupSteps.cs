namespace AscendantEmpire.FrontendContracts.CampaignMaps.GetPlayerBattleMap;

/// <summary>
/// Where one of the Player's groups could step from where it stands, turn or no turn, and what else it could do.
/// </summary>
public interface IBattleMapGroupSteps
{
    /// <summary>Every Unit or piece that moves together, by its id in this battle.</summary>
    IReadOnlyCollection<int> BattleUnitIds { get; }

    /// <summary>The tiles around the group that the Player has explored.</summary>
    IReadOnlyCollection<IBattleMapStep> Steps { get; }

    /// <summary>The actions its toolbar offers.</summary>
    IReadOnlyCollection<IBattleMapAction> Actions { get; }
}
