using AscendantEmpire.Domain.Enums.Battle;

namespace AscendantEmpire.FrontendContracts.CampaignMaps.GetPlayerBattleMap;

/// <summary>
/// One action offered for a group on the battle map. One it could never take is left out.
/// </summary>
public interface IBattleMapAction
{
    BattleActionType ActionType { get; }

    string Label { get; }

    /// <summary>The action's fixed position in the toolbar. Ascending.</summary>
    int DisplayOrder { get; }

    bool IsEnabled { get; }

    /// <summary>Every reason the action is unavailable. Empty when it can be taken.</summary>
    IReadOnlyCollection<string> DisabledReasons { get; }
}
