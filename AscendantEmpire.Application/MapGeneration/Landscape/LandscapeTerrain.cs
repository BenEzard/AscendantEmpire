using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.MapGeneration.Landscape;

/// <summary>
/// The height and biome of every cell in the landscape.
/// </summary>
/// <remarks>
/// <para>
/// Each campaign tile sets how high and how rough the land is at its centre, and everything between is blended from the nearest centres. Heights are never stretched to fill a
/// Battle Map, so Flat country stays flat, and any two maps that show the same cell agree about it.
/// </para>
/// <para>
/// Water appears only near a water tile or along a river, and dry land only near a land tile.
/// </para>
/// </remarks>
/// <param name="seed">The landscape seed.</param>
/// <param name="inner">How many cells a campaign tile is across.</param>
/// <param name="neighbourhood">The campaign tiles to shape the land from.</param>
internal sealed class LandscapeTerrain(long seed, int inner, CampaignNeighbourhood neighbourhood)
{
    private const int _LOWEST = (int)BattleMapAltitude.DeepWater;
    private const int _HIGHEST = (int)BattleMapAltitude.Peak;

    private const int _HEIGHT_FEATURES = 3;
    private const int _HEIGHT_OCTAVES = 3;

    /// <summary>How rough the land must be before it has bluffs, which keeps cliffs out of Flat country.</summary>
    private const double _BLUFF_ROUGHNESS = 2;
    private const double _BLUFF_HEIGHT = 3;
    private const int _BLUFF_FEATURES = 2;

    private const int _BIOME_FEATURES = 4;
    private const int _BIOME_OCTAVES = 2;

    /// <summary>How far one biome may reach into the next, as a fraction of a campaign tile.</summary>
    private const double _BIOME_REACH = 0.35;

    private readonly LandscapeRivers _rivers = new(seed, inner, neighbourhood);
    private readonly LandscapeNoise _heightNoise = CreateNoise(seed, 1, neighbourhood);
    private readonly LandscapeNoise _bluffNoise = CreateNoise(seed, 2, neighbourhood);
    private readonly LandscapeNoise _bluffPresenceNoise = CreateNoise(seed, 3, neighbourhood);
    private readonly LandscapeNoise _biomeNoiseX = CreateNoise(seed, 4, neighbourhood);
    private readonly LandscapeNoise _biomeNoiseY = CreateNoise(seed, 5, neighbourhood);

    /// <summary>A campaign tile whose centre is near a cell, and how much say it has there.</summary>
    private readonly record struct Influence(CampaignLandscapeTile Tile, double Weight);

    internal int GetAltitude(int cellX, int cellY)
    {
        int land = GetLandAltitude(LandscapePosition.FromCell(cellX, cellY, inner));

        if (_rivers.GetDepth(cellX, cellY) is int depth)
        {
            return Math.Min(land, depth);
        }

        return land > 0 && _rivers.GetBankLimit(cellX, cellY) is int limit ? Math.Min(land, limit) : land;
    }

    /// <param name="altitude">The cell's altitude, from <see cref="GetAltitude"/>.</param>
    internal BiomeType GetBiome(int cellX, int cellY, int altitude)
    {
        if (altitude < 0)
        {
            return altitude == _LOWEST ? BiomeType.Ocean : BiomeType.Coastal;
        }

        LandscapePosition position = LandscapePosition.FromCell(cellX, cellY, inner);
        double nudgedX = position.FractionX + (_BIOME_REACH * _biomeNoiseX.Sample(position, _BIOME_FEATURES, _BIOME_OCTAVES));
        double nudgedY = position.FractionY + (_BIOME_REACH * _biomeNoiseY.Sample(position, _BIOME_FEATURES, _BIOME_OCTAVES));

        BiomeType biome = neighbourhood.GetTile(position.TileX + (int)Math.Floor(nudgedX), position.TileY + (int)Math.Floor(nudgedY)).Biome;

        if (!IsWater(biome))
        {
            return biome;
        }

        // Dry ground on a water tile takes the look of the nearest land. The heaviest influence is the nearest.
        return GetInfluences(position)
            .Where(influence => !IsWater(influence.Tile.Biome))
            .OrderByDescending(influence => influence.Weight)
            .Select(influence => (BiomeType?)influence.Tile.Biome)
            .FirstOrDefault() ?? biome;
    }

    private int GetLandAltitude(LandscapePosition position)
    {
        double level = 0;
        double roughness = 0;
        double landWeight = 0;

        foreach (Influence influence in GetInfluences(position))
        {
            (double tileLevel, double tileRoughness, bool isLand) = Describe(influence.Tile);

            level += influence.Weight * tileLevel;
            roughness += influence.Weight * tileRoughness;
            landWeight += isLand ? influence.Weight : 0;
        }

        double height = level + (roughness * _heightNoise.Sample(position, _HEIGHT_FEATURES, _HEIGHT_OCTAVES)) + GetBluff(position, roughness);

        // With no water near, nothing sinks below ground, and with no land near, nothing breaks the surface.
        height = Math.Max(height, -6 * (1 - landWeight));
        height = Math.Min(height, -1 + (8 * landWeight));

        return Math.Clamp((int)Math.Floor(height + 0.5), _LOWEST, _HIGHEST);
    }

    /// <summary>
    /// The extra height on the upper side of a bluff, which is what puts a cliff in otherwise rolling hills.
    /// </summary>
    private double GetBluff(LandscapePosition position, double roughness)
    {
        if (roughness <= _BLUFF_ROUGHNESS || _bluffNoise.Sample(position, _BLUFF_FEATURES) < 0)
        {
            return 0;
        }

        double presence = Math.Clamp(_bluffPresenceNoise.Sample(position, _BLUFF_FEATURES) * 4, 0, 1);

        return _BLUFF_HEIGHT * presence * Math.Min(1, roughness - _BLUFF_ROUGHNESS);
    }

    /// <summary>
    /// The campaign tiles whose centres surround a point, weighted by how near they are. The weights add up to one.
    /// </summary>
    private Influence[] GetInfluences(LandscapePosition position)
    {
        (int left, double acrossX) = GetSpan(position.TileX, position.FractionX);
        (int top, double acrossY) = GetSpan(position.TileY, position.FractionY);

        return
        [
            new Influence(neighbourhood.GetTile(left, top), (1 - acrossX) * (1 - acrossY)),
            new Influence(neighbourhood.GetTile(left + 1, top), acrossX * (1 - acrossY)),
            new Influence(neighbourhood.GetTile(left, top + 1), (1 - acrossX) * acrossY),
            new Influence(neighbourhood.GetTile(left + 1, top + 1), acrossX * acrossY)
        ];
    }

    /// <summary>
    /// The tile whose centre comes before a point, and how far the point is towards the next one, eased at both ends.
    /// </summary>
    private static (int Tile, double Across) GetSpan(int tile, double fraction)
    {
        (int before, double across) = fraction < 0.5 ? (tile - 1, fraction + 0.5) : (tile, fraction - 0.5);

        return (before, across * across * (3 - (2 * across)));
    }

    private static (double Level, double Roughness, bool IsLand) Describe(CampaignLandscapeTile tile)
    {
        return tile.EffectiveGeography switch
        {
            CampaignMapGeographyType.DeepWater => (-2.4, 0.2, false),
            CampaignMapGeographyType.ShallowWater => (-1.2, 0.9, false),
            CampaignMapGeographyType.Hilly or CampaignMapGeographyType.Mountainous => (2.0, 3.2, true),
            _ => (0.1, 1.1, true)
        };
    }

    private static bool IsWater(BiomeType biome)
    {
        return biome is BiomeType.Coastal or BiomeType.Ocean;
    }

    private static LandscapeNoise CreateNoise(long seed, int layer, CampaignNeighbourhood neighbourhood)
    {
        return new LandscapeNoise(unchecked((long)LandscapeMath.Hash(seed, layer, 0)), neighbourhood.Geometry);
    }
}
