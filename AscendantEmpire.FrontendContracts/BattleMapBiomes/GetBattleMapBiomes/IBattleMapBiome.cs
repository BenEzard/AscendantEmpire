using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.FrontendContracts.BattleMapBiomes.GetBattleMapBiomes;

/// <summary>
/// One detailed biome a Battle Map tile can have, with how the map shows it.
/// </summary>
public interface IBattleMapBiome
{
    BattleMapBiomeType BattleMapBiomeType { get; }

    string Name { get; }

    /// <summary>HTML colour string the tile is filled with.</summary>
    string MapEditorHtmlColor { get; }

    /// <summary>Named texture drawn over the fill, e.g. "Reeds"; <see langword="null"/> for a plain fill.</summary>
    string? MapEditorIcon { get; }
}
