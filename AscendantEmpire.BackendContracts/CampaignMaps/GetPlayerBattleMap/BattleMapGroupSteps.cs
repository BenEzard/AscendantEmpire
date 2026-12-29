using AscendantEmpire.FrontendContracts.CampaignMaps.GetPlayerBattleMap;

namespace AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerBattleMap;

public record BattleMapGroupSteps : IBattleMapGroupSteps
{
    public required IReadOnlyCollection<int> BattleUnitIds { get; init; }
    public required IReadOnlyCollection<IBattleMapStep> Steps { get; init; }
    public required IReadOnlyCollection<IBattleMapAction> Actions { get; init; }
}
