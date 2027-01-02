using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.MapGeneration.Landscape;

/// <summary>
/// The patches of detailed ground cover, such as Marsh, Tall Grass or Thicket, scattered over a Battle Map's campaign biomes.
/// </summary>
/// <remarks>
/// <para>
/// The landscape is cut into squares, and each square may hold one round, ragged patch. A square draws one number that picks a rule for whichever campaign biome a cell has,
/// so a patch takes the sub-biome that suits the ground under it. A cell then joins the patch only where the rule's altitude and setting allow, so a patch stops at the shore
/// or the hillside. Where patches overlap, the one with the lowest priority draw wins.
/// </para>
/// <para>
/// A cell needs only the seed, its position and its own <see cref="SubBiomeSite"/>, so Battle Maps that share ground agree about it. Placement is code rather than data so a
/// running game cannot change under its players; see BM-12. The numbers in <see cref="RULES"/> are the ones to tune.
/// </para>
/// </remarks>
internal static class LandscapeSubBiomes
{
    /// <summary>Follows the layers the rest of the landscape uses.</summary>
    private const int _NOISE_LAYER = 12;

    /// <summary>How many cells across each square that may hold a patch is.</summary>
    internal const int SPACING = 8;

    /// <summary>How far a patch can reach from its centre: one more than the largest radius, for the ragged edge.</summary>
    internal const int REACH = 5;

    /// <summary>How far a cell looks for sea to count as shoreline.</summary>
    internal const int SHORE_REACH = 2;

    /// <summary>How far a cell looks for a river to count as a river bank.</summary>
    internal const int BANK_REACH = 1;

    private const int _EDGE_DRAW_BASE = 16;

    private static readonly BiomeType[] _SHORELINE_BIOMES = [BiomeType.Desert, BiomeType.Arid, BiomeType.Grassland, BiomeType.Woodland, BiomeType.Forest, BiomeType.Jungle];

    /// <summary>
    /// Every sub-biome and where it may lie. A rule's share is the fraction of the ground it may appear on that it roughly covers; the shares under any one campaign biome
    /// add up to no more than a quarter, or 0.37 under Jungle for its denser Thicket, so most of a Battle Map keeps its plain biome.
    /// </summary>
    internal static readonly IReadOnlyList<SubBiomeRule> RULES =
    [
        new(BattleMapBiomeType.Beach, _SHORELINE_BIOMES, Share: 0.04, Smallest: 2, Largest: 4, Lowest: 0, Highest: 0, Setting.Shoreline),
        new(BattleMapBiomeType.RockyShore, [BiomeType.Arid, BiomeType.Ice, BiomeType.Tundra, BiomeType.Grassland, BiomeType.Woodland, BiomeType.Forest], 0.03, 2, 3, 0, 2, Setting.Shoreline),
        new(BattleMapBiomeType.SaltMarsh, [BiomeType.Grassland, BiomeType.Tundra], 0.03, 2, 4, 0, 0, Setting.Shoreline),
        new(BattleMapBiomeType.Mangrove, [BiomeType.Jungle], 0.04, 2, 4, 0, 0, Setting.Shoreline),

        new(BattleMapBiomeType.Shallows, [BiomeType.Coastal], 0.12, 2, 4, -1, -1, Setting.SeaWater),
        new(BattleMapBiomeType.Reef, [BiomeType.Coastal], 0.05, 1, 3, -1, -1, Setting.SeaWater),

        new(BattleMapBiomeType.DuneSea, [BiomeType.Desert], 0.10, 3, 4, 0, 2),
        new(BattleMapBiomeType.SaltFlat, [BiomeType.Desert], 0.05, 2, 4, 0, 0),
        new(BattleMapBiomeType.Wadi, [BiomeType.Desert, BiomeType.Arid], 0.04, 1, 3, 0, 1),
        new(BattleMapBiomeType.Oasis, [BiomeType.Desert], 0.01, 1, 2, 0, 0),

        new(BattleMapBiomeType.Scrub, [BiomeType.Arid], 0.12, 2, 4, 0, 3),

        new(BattleMapBiomeType.DeepSnow, [BiomeType.Ice, BiomeType.Tundra], 0.12, 2, 4, 0, 5),
        new(BattleMapBiomeType.CrevasseField, [BiomeType.Ice], 0.06, 1, 3, 1, 5),

        new(BattleMapBiomeType.Bog, [BiomeType.Tundra], 0.05, 2, 4, 0, 1),

        new(BattleMapBiomeType.TallGrass, [BiomeType.Grassland], 0.10, 2, 4, 0, 2),
        new(BattleMapBiomeType.Marsh, [BiomeType.Grassland], 0.03, 2, 3, 0, 0),
        new(BattleMapBiomeType.Marsh, [BiomeType.Woodland, BiomeType.Forest, BiomeType.Jungle], 0.03, 2, 3, 0, 0, Setting.RiverBank),

        new(BattleMapBiomeType.Thicket, [BiomeType.Woodland, BiomeType.Forest], 0.08, 2, 4, 0, 3),
        new(BattleMapBiomeType.Thicket, [BiomeType.Jungle], 0.20, 2, 4, 0, 3),
        new(BattleMapBiomeType.Clearing, [BiomeType.Woodland, BiomeType.Forest, BiomeType.Jungle], 0.04, 1, 3, 0, 3),

        new(BattleMapBiomeType.WaterBody, [BiomeType.Arid, BiomeType.Tundra, BiomeType.Grassland, BiomeType.Woodland, BiomeType.Forest, BiomeType.Jungle], 0.02, 1, 2, 0, 1),
    ];

    /// <summary>The sub-biomes no tree may stand on, whatever the campaign biome beneath would grow.</summary>
    private static readonly HashSet<BattleMapBiomeType> _TREELESS =
    [
        BattleMapBiomeType.Beach,
        BattleMapBiomeType.RockyShore,
        BattleMapBiomeType.SaltMarsh,
        BattleMapBiomeType.SaltFlat,
        BattleMapBiomeType.Clearing,
        BattleMapBiomeType.WaterBody,
        BattleMapBiomeType.Ford,
        BattleMapBiomeType.Stream,
    ];

    private static readonly Dictionary<BiomeType, PickableRule[]> _RULES_BY_BIOME = BuildPickableRules();

    /// <summary>Where a rule's sub-biome may lie, beyond its campaign biomes and altitude.</summary>
    internal enum Setting
    {
        Anywhere,

        /// <summary>Land within <see cref="SHORE_REACH"/> of sea, which is water that is not a river.</summary>
        Shoreline,

        /// <summary>Land within <see cref="BANK_REACH"/> of a river.</summary>
        RiverBank,

        /// <summary>Water that is not a river.</summary>
        SeaWater,
    }

    private enum Draw
    {
        CentreX,
        CentreY,
        Pick,
        Size,
        Priority,
    }

    /// <summary>
    /// One sub-biome, the campaign biomes it may appear under, and how much of them it covers in patches of a radius from <paramref name="Smallest"/> to <paramref name="Largest"/>.
    /// </summary>
    /// <param name="Lowest">The lowest altitude it may lie at.</param>
    /// <param name="Highest">The highest altitude it may lie at.</param>
    internal sealed record SubBiomeRule(
        BattleMapBiomeType Biome,
        BiomeType[] Under,
        double Share,
        int Smallest,
        int Largest,
        int Lowest,
        int Highest,
        Setting Setting = Setting.Anywhere);

    /// <summary>
    /// What the sub-biome of a cell that is not river is chosen from: its campaign biome, its altitude, and the water around it.
    /// </summary>
    internal readonly record struct SubBiomeSite(BiomeType Biome, int Altitude, bool NearSea, bool NearRiver);

    /// <summary>A rule with the slice of a square's pick draw that chooses it, for one campaign biome.</summary>
    private sealed record PickableRule(SubBiomeRule Rule, double From, double To);

    /// <summary>
    /// How likely a square is to hold a patch of this rule, so that its patches cover <see cref="SubBiomeRule.Share"/> of the ground on average.
    /// </summary>
    internal static double GetChance(SubBiomeRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        double meanArea = Enumerable.Range(rule.Smallest, rule.Largest - rule.Smallest + 1).Average(CountCellsWithin);

        return rule.Share * SPACING * SPACING / meanArea;
    }

    internal static bool SuppressesTrees(BattleMapBiomeType biome)
    {
        return _TREELESS.Contains(biome);
    }

    /// <summary>
    /// The plain battle-map biome of a campaign biome, which shares its number.
    /// </summary>
    internal static BattleMapBiomeType GetPlain(BiomeType biome)
    {
        return (BattleMapBiomeType)(int)biome;
    }

    /// <summary>
    /// The battle-map biome of one cell: a sub-biome when a patch covers it, otherwise the plain row of its campaign biome.
    /// </summary>
    /// <param name="cellX">The cell's column, numbered across the whole campaign map. It may lie off the map.</param>
    /// <param name="cellY">The cell's row.</param>
    /// <param name="inner">How many cells a campaign tile is across.</param>
    internal static BattleMapBiomeType Choose(long seed, int cellX, int cellY, int inner, CampaignMapGeometry geometry, SubBiomeSite site)
    {
        ArgumentNullException.ThrowIfNull(geometry);

        if (!_RULES_BY_BIOME.TryGetValue(site.Biome, out PickableRule[]? rules))
        {
            return GetPlain(site.Biome);
        }

        long layerSeed = unchecked((long)LandscapeMath.Hash(seed, _NOISE_LAYER, 0));
        LandscapeGridAxis axisX = new(cellX, geometry.WrapsHorizontally ? geometry.Width * inner : null, SPACING, REACH);
        LandscapeGridAxis axisY = new(cellY, geometry.WrapsVertically ? geometry.Height * inner : null, SPACING, REACH);

        SubBiomeRule? chosen = null;
        double chosenPriority = double.MaxValue;

        foreach (int squareY in axisY.GetSquaresNearby())
        {
            foreach (int squareX in axisX.GetSquaresNearby())
            {
                long squareSeed = unchecked((long)LandscapeMath.Hash(layerSeed, squareX, squareY));
                double pick = GetDraw(squareSeed, (int)Draw.Pick);
                SubBiomeRule? rule = rules.FirstOrDefault(candidate => pick >= candidate.From && pick < candidate.To)?.Rule;

                if (rule is null || !Fits(rule, site))
                {
                    continue;
                }

                int? offsetX = axisX.GetOffsetFromCentre(squareX, GetDraw(squareSeed, (int)Draw.CentreX));
                int? offsetY = axisY.GetOffsetFromCentre(squareY, GetDraw(squareSeed, (int)Draw.CentreY));

                if (offsetX is null || offsetY is null || !IsInPatch(rule, squareSeed, offsetX.Value, offsetY.Value))
                {
                    continue;
                }

                double priority = GetDraw(squareSeed, (int)Draw.Priority);

                if (priority < chosenPriority)
                {
                    chosen = rule;
                    chosenPriority = priority;
                }
            }
        }

        return chosen?.Biome ?? GetPlain(site.Biome);
    }

    private static bool Fits(SubBiomeRule rule, SubBiomeSite site)
    {
        if (site.Altitude < rule.Lowest || site.Altitude > rule.Highest)
        {
            return false;
        }

        bool isLand = site.Altitude >= 0;

        return rule.Setting switch
        {
            Setting.Shoreline => isLand && site.NearSea,
            Setting.RiverBank => isLand && site.NearRiver,
            Setting.SeaWater => !isLand,
            _ => true,
        };
    }

    /// <summary>
    /// Whether a cell this far from a patch's centre is inside it. The edge moves by up to a cell either way, so patches are not perfect circles.
    /// </summary>
    private static bool IsInPatch(SubBiomeRule rule, long squareSeed, int offsetX, int offsetY)
    {
        int radius = rule.Smallest + (int)(GetDraw(squareSeed, (int)Draw.Size) * (rule.Largest - rule.Smallest + 1));
        long edgeSeed = unchecked((long)LandscapeMath.Hash(squareSeed, _EDGE_DRAW_BASE, 0));
        double edge = (GetDraw(unchecked((long)LandscapeMath.Hash(edgeSeed, offsetX, offsetY)), 0) - 0.5) * 2 * radius;

        return (offsetX * offsetX) + (offsetY * offsetY) <= (radius * radius) + edge;
    }

    private static double GetDraw(long squareSeed, int draw)
    {
        return (LandscapeMath.Hash(squareSeed, draw, 0) >> 11) / (double)(1UL << 53);
    }

    private static int CountCellsWithin(int radius)
    {
        int count = 0;

        for (int y = -radius; y <= radius; y++)
        {
            for (int x = -radius; x <= radius; x++)
            {
                if ((x * x) + (y * y) <= radius * radius)
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static Dictionary<BiomeType, PickableRule[]> BuildPickableRules()
    {
        return RULES
            .SelectMany(rule => rule.Under, (rule, biome) => (Biome: biome, Rule: rule))
            .GroupBy(entry => entry.Biome)
            .ToDictionary(
                group => group.Key,
                group =>
                {
                    double from = 0;

                    return group
                        .Select(entry =>
                        {
                            double to = from + GetChance(entry.Rule);
                            PickableRule pickable = new(entry.Rule, from, to);
                            from = to;

                            return pickable;
                        })
                        .ToArray();
                });
    }
}
