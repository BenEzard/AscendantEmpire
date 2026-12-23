using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.BackendContracts.BattleMapBiomes;

/// <summary>
/// One Battle Map Biome to create or update in the catalogue, matched on <see cref="BattleMapBiomeType"/>.
/// </summary>
public record UpsertBattleMapBiomeDto
{
    public required BattleMapBiomeType BattleMapBiomeType { get; init; }

    public required string Name { get; init; }

    /// <summary>
    /// HTML colour string the biome is filled with, e.g. "#98c760".
    /// </summary>
    public required string MapEditorHtmlColor { get; init; }

    /// <summary>
    /// Named texture or icon drawn over the fill; <see langword="null"/> for a plain fill.
    /// </summary>
    public string? MapEditorIcon { get; init; }
}
