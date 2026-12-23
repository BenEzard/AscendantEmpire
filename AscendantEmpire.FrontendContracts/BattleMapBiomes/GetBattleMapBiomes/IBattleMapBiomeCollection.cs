namespace AscendantEmpire.FrontendContracts.BattleMapBiomes.GetBattleMapBiomes;

public interface IBattleMapBiomeCollection
{
    IReadOnlyCollection<IBattleMapBiome> Biomes { get; }
}
