namespace AscendantEmpire.Domain.Enums.Maps;

/// <summary>
/// Every resource a campaign tile's biome yields: the four foods and the three materials. What a Player's yield modifiers name.
/// </summary>
/// <remarks>
/// The food members share their values with <see cref="SustenanceResource"/> and the material members with <see cref="MaterialResource"/>, so either subset casts
/// straight onto this enum. Those two stay because they behave differently on a tile: food depletes and regrows, materials do neither. See
/// <c>docs/design/campaign-map/food-yield.md</c>.
/// </remarks>
public enum TileResource
{
    Forage = 1,
    Hunt = 2,
    Fish = 3,
    Fodder = 4,
    Wood = 5,
    Stone = 6,
    Bone = 7
}
