using AscendantEmpire.Domain.Enums.Maps;

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AscendantEmpire.Domain.Entities.Maps.BattleMaps;

/// <summary>
/// One detailed biome a Battle Map tile can have, with how the map shows it.
/// </summary>
/// <remarks>
/// Where a biome may appear is placement rules in code, not data, so this row carries none of it.
/// </remarks>
public class BattleMapBiome
{
    public const int NAME_MAX_LENGTH = 50;
    public const int MAP_EDITOR_ICON_MAX_LENGTH = 50;

    /// <summary>
    /// Unique identifier for this Battle Map Biome.
    /// </summary>
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None)]
    public BattleMapBiomeType BattleMapBiomeTypeId { get; set; }

    /// <summary>
    /// User-friendly name of this Battle Map Biome.
    /// </summary>
    [MaxLength(NAME_MAX_LENGTH)]
    public string Name { get; set; } = null!;

    /// <summary>
    /// HTML colour string this Battle Map Biome is filled with.
    /// </summary>
    public string MapEditorHtmlColor { get; set; } = null!;

    /// <summary>
    /// Named texture or icon drawn over the fill, e.g. "Reeds"; <see langword="null"/> for a plain fill.
    /// </summary>
    [MaxLength(MAP_EDITOR_ICON_MAX_LENGTH)]
    public string? MapEditorIcon { get; set; }
}
