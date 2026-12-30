namespace AscendantEmpire.Domain.Enums.Maps;

/// <summary>
/// Every yield a biome sets and a Player's yield modifiers name: the foods, the materials, and the Fish a river adds.
/// </summary>
/// <remarks>
/// <para>
/// The food members share their values with <see cref="SustenanceResource"/> and the material members with <see cref="MaterialResource"/>, so either subset casts
/// straight onto this enum. Those two stay because they behave differently on a tile: food depletes and regrows, materials do neither. See
/// <c>docs/design/campaign-map/tile-yield.md</c>.
/// </para>
/// <para>
/// <see cref="RiverFish"/> is in neither subset. It only sets how much <see cref="Fish"/> a river adds, and is never harvested, eaten or banked itself.
/// </para>
/// </remarks>
public enum TileResource
{
    Forage = 1,
    Hunt = 2,
    Fish = 3,
    Fodder = 4,
    Wood = 5,
    Stone = 6,
    Bone = 7,

    /// <summary>The Fish one Medium river edge adds to a land tile. A Large edge adds double.</summary>
    RiverFish = 8
}
