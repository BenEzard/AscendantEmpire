using AscendantEmpire.Domain.Enums.Battle;
using AscendantEmpire.FrontendContracts.CampaignMaps.GetPlayerBattleMap;

namespace AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerBattleMap;

public record BattleMapAction : IBattleMapAction
{
    public BattleActionType ActionType { get; init; }
    public required string Label { get; init; }
    public int DisplayOrder { get; init; }
    public bool IsEnabled { get; init; }
    public required IReadOnlyCollection<string> DisabledReasons { get; init; }
}
