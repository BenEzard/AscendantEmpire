namespace AscendantEmpire.Domain.Enums.Maps;

/// <summary>
/// The four renewable food resources a campaign tile's biome provides.
/// </summary>
/// <remarks>
/// The food subset of <see cref="TileResource"/>, with the same values, so a sustenance resource casts onto the resource its yield modifiers name. Kept apart from
/// <see cref="MaterialResource"/> because only food depletes and regrows. See the Biome section of <c>docs/design/campaign-map/tiles.md</c>.
/// </remarks>
public enum SustenanceResource
{
    Forage = 1,
    Hunt = 2,
    Fish = 3,
    Fodder = 4
}
