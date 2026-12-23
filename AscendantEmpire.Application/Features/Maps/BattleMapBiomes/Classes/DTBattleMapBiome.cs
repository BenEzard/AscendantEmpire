using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.FrontendContracts.BattleMapBiomes.GetBattleMapBiomes;

namespace AscendantEmpire.Application.Features.Maps.BattleMapBiomes.Classes;

public sealed record DTBattleMapBiome : IBattleMapBiome
{
    public BattleMapBiomeType BattleMapBiomeType { get; init; }
    public required string Name { get; init; }
    public required string MapEditorHtmlColor { get; init; }
    public string? MapEditorIcon { get; init; }
}
