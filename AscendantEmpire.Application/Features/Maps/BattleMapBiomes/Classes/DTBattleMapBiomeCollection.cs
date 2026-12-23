using AscendantEmpire.FrontendContracts.BattleMapBiomes.GetBattleMapBiomes;

namespace AscendantEmpire.Application.Features.Maps.BattleMapBiomes.Classes;

public sealed record DTBattleMapBiomeCollection : IBattleMapBiomeCollection
{
    public required IReadOnlyCollection<IBattleMapBiome> Biomes { get; init; }
}
