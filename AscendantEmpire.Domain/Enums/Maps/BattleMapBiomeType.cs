namespace AscendantEmpire.Domain.Enums.Maps;

/// <summary>
/// The detailed biome a Battle Map tile can have.
/// </summary>
/// <remarks>
/// The plain members share their numbers with <see cref="BiomeType"/>, so a Battle Map tile's campaign biome copies straight across. Sub-biomes start at 100,
/// grouped in tens by the campaign family they belong to; the 200s are inland water that appears under many families.
/// </remarks>
public enum BattleMapBiomeType
{
    Unknown = 0,

    Coastal = 1,
    Ocean = 2,

    Desert = 3,
    Arid = 4,
    Ice = 5,
    Tundra = 6,

    Grassland = 7,
    Forest = 8,
    Jungle = 9,
    Woodland = 10,

    Void = 11,

    Beach = 100,
    RockyShore = 101,
    SaltMarsh = 102,

    Shallows = 110,
    Reef = 112,
    Mangrove = 113,

    DuneSea = 130,
    SaltFlat = 131,
    Wadi = 132,
    Oasis = 133,

    Scrub = 140,

    DeepSnow = 150,
    CrevasseField = 151,

    Bog = 160,

    TallGrass = 170,
    Marsh = 171,

    Thicket = 180,
    Clearing = 181,

    WaterBody = 200,

    /// <summary>
    /// A crossable stretch of river; placed only on <see cref="RiverWidth.Medium"/> river tiles.
    /// </summary>
    Ford = 201,

    /// <summary>
    /// A stream too small for the campaign map, running over the land at its own height.
    /// </summary>
    Stream = 202,

    /// <summary>
    /// A shallow river, <see cref="RiverWidth.Medium"/> on the campaign map.
    /// </summary>
    MediumRiver = 203,

    /// <summary>
    /// A deep river, <see cref="RiverWidth.Large"/> on the campaign map.
    /// </summary>
    MajorRiver = 204
}
