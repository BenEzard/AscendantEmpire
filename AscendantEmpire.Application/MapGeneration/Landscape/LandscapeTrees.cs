using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.MapGeneration.Landscape;

/// <summary>
/// Which tiles of a Battle Map have a tree standing on them.
/// </summary>
/// <remarks>
/// Every cell of the landscape has a fixed place in the felling order, and its tree stands while the timber left reaches that place. Felling therefore thins a forest and
/// regrowth brings the same trees back, with nothing stored. Open ground takes its trees from <see cref="LandscapeTreeClusters"/> instead. See "Trees" in <c>docs/campaign-and-battle-maps.md</c>.
/// </remarks>
internal static class LandscapeTrees
{
    /// <summary>Follows the layers <see cref="LandscapeTerrain"/> uses, so trees take no pattern from the land.</summary>
    private const int _NOISE_LAYER = 6;

    // The 53 bits a double holds exactly, so a place can never round up to 1.
    private const int _PLACE_BITS = 53;

    internal static bool IsWooded(BiomeType biome)
    {
        return biome is BiomeType.Forest or BiomeType.Jungle or BiomeType.Woodland;
    }

    /// <summary>
    /// Whether a tile of this biome can have a tree, either from the timber of a wooded biome or as part of a cluster on open ground.
    /// </summary>
    internal static bool CanHoldTree(BiomeType biome)
    {
        return IsWooded(biome) || LandscapeTreeClusters.CanHoldCluster(biome);
    }

    /// <summary>
    /// When a cell's tree is felled, from 0 for the last to go up to, but never reaching, 1 for the first.
    /// </summary>
    /// <param name="cellX">The cell's column, numbered across the whole campaign map. It may lie off the map.</param>
    /// <param name="cellY">The cell's row.</param>
    /// <param name="inner">How many cells a campaign tile is across.</param>
    internal static double GetFellingPlace(long seed, int cellX, int cellY, int inner, CampaignMapGeometry geometry)
    {
        ArgumentNullException.ThrowIfNull(geometry);

        int x = geometry.WrapsHorizontally ? LandscapeMath.Modulo(cellX, geometry.Width * inner) : cellX;
        int y = geometry.WrapsVertically ? LandscapeMath.Modulo(cellY, geometry.Height * inner) : cellY;
        long layerSeed = unchecked((long)LandscapeMath.Hash(seed, _NOISE_LAYER, 0));

        return (LandscapeMath.Hash(layerSeed, x, y) >> (64 - _PLACE_BITS)) / (double)(1UL << _PLACE_BITS);
    }

    /// <summary>
    /// Works out which tiles of one Battle Map have a tree.
    /// </summary>
    /// <param name="seed">The landscape seed.</param>
    /// <param name="battleSize">The width and height of the Battle Map.</param>
    /// <param name="centre">The campaign tile the Battle Map belongs to.</param>
    /// <param name="biomes">The Battle Map's campaign biomes, row by row.</param>
    /// <param name="battleMapBiomes">The Battle Map's detailed ground cover, row by row. A tile whose cover holds no trees has none.</param>
    /// <param name="coverByCoord">The campaign tile and those around it. One left out has no say in where trees stand.</param>
    /// <returns>Whether each tile has a tree, in the order of <paramref name="biomes"/>.</returns>
    /// <exception cref="ArgumentException">There is not exactly one biome and one ground cover for each tile.</exception>
    internal static bool[] Place(
        long seed,
        int battleSize,
        Coord centre,
        CampaignMapGeometry geometry,
        IReadOnlyList<BiomeType> biomes,
        IReadOnlyList<BattleMapBiomeType> battleMapBiomes,
        IReadOnlyDictionary<Coord, TreeCover> coverByCoord)
    {
        ArgumentNullException.ThrowIfNull(centre);
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(biomes);
        ArgumentNullException.ThrowIfNull(battleMapBiomes);
        ArgumentNullException.ThrowIfNull(coverByCoord);

        if (biomes.Count != battleSize * battleSize || battleMapBiomes.Count != biomes.Count)
        {
            throw new ArgumentException(
                $"A Battle Map of size {battleSize} has {battleSize * battleSize} tiles, but {biomes.Count} biomes and {battleMapBiomes.Count} ground covers were given.",
                nameof(biomes));
        }

        int inner = battleSize - (BattleMapGenerator.BORDER_WIDTH * 2);
        int firstCellX = (centre.X * inner) - BattleMapGenerator.BORDER_WIDTH;
        int firstCellY = (centre.Y * inner) - BattleMapGenerator.BORDER_WIDTH;

        NearbyTile[] nearbyTiles = GetNearbyTiles(centre, geometry, coverByCoord);
        bool[] trees = new bool[biomes.Count];

        for (int index = 0; index < trees.Length; index++)
        {
            int cellX = firstCellX + (index % battleSize);
            int cellY = firstCellY + (index / battleSize);

            if (LandscapeSubBiomes.SuppressesTrees(battleMapBiomes[index]))
            {
                continue;
            }

            if (!IsWooded(biomes[index]))
            {
                trees[index] = LandscapeTreeClusters.HasTree(seed, cellX, cellY, inner, geometry, biomes[index]);

                continue;
            }

            trees[index] = GetFellingPlace(seed, cellX, cellY, inner, geometry) < GetCoverage(cellX, cellY, inner, biomes[index], nearbyTiles);
        }

        return trees;
    }

    /// <summary>A campaign tile near the Battle Map: where it lies as seen from the centre, which may be off the map, and which tile that really is.</summary>
    private readonly record struct NearbyTile(int PlainX, int PlainY, Coord Coord, TreeCover Cover);

    private static NearbyTile[] GetNearbyTiles(Coord centre, CampaignMapGeometry geometry, IReadOnlyDictionary<Coord, TreeCover> coverByCoord)
    {
        List<NearbyTile> nearbyTiles = [];

        for (int plainY = centre.Y - 1; plainY <= centre.Y + 1; plainY++)
        {
            for (int plainX = centre.X - 1; plainX <= centre.X + 1; plainX++)
            {
                Coord coord = new(
                    geometry.WrapsHorizontally ? LandscapeMath.Modulo(plainX, geometry.Width) : plainX,
                    geometry.WrapsVertically ? LandscapeMath.Modulo(plainY, geometry.Height) : plainY);

                if (coverByCoord.TryGetValue(coord, out TreeCover cover))
                {
                    nearbyTiles.Add(new NearbyTile(plainX, plainY, coord, cover));
                }
            }
        }

        return [.. nearbyTiles];
    }

    /// <summary>
    /// The coverage of the nearest campaign tile with the same biome, or 0 when there is none within reach.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The reach stops short of any tile that only one of two overlapping Battle Maps can see, so both choose from the same tiles. Generated woods never spill that far.
    /// </para>
    /// <para>
    /// Ties go by the tile's real coordinates, so that every Battle Map showing the cell settles them the same way.
    /// </para>
    /// </remarks>
    private static double GetCoverage(int cellX, int cellY, int inner, BiomeType biome, NearbyTile[] nearbyTiles)
    {
        int reach = inner - BattleMapGenerator.BORDER_WIDTH;

        return nearbyTiles
            .Where(tile => tile.Cover.Biome == biome)
            .Select(tile => new { tile.Coord, tile.Cover.Coverage, SquaredDistance = GetSquaredDistance(cellX, cellY, inner, tile) })
            .Where(tile => tile.SquaredDistance <= reach * reach)
            .OrderBy(tile => tile.SquaredDistance)
            .ThenBy(tile => tile.Coord.Y)
            .ThenBy(tile => tile.Coord.X)
            .Select(tile => tile.Coverage)
            .FirstOrDefault();
    }

    private static int GetSquaredDistance(int cellX, int cellY, int inner, NearbyTile tile)
    {
        int distanceX = GetDistanceToSpan(cellX, tile.PlainX * inner, inner);
        int distanceY = GetDistanceToSpan(cellY, tile.PlainY * inner, inner);

        return (distanceX * distanceX) + (distanceY * distanceY);
    }

    private static int GetDistanceToSpan(int cell, int first, int length)
    {
        return Math.Max(0, Math.Max(first - cell, cell - (first + length - 1)));
    }
}
