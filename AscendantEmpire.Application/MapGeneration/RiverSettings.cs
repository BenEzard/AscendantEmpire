using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.MapGeneration;

/// <summary>Parameters for the river generation pass.</summary>
public sealed class RiverSettings
{
    /// <summary>How many land tiles there are for every river that rises.</summary>
    public int LandTilesPerRiver { get; init; } = 40;

    /// <summary>How many river edges must drain through an edge before it is Large.</summary>
    public int LargeCatchment { get; init; } = 12;

    /// <summary>The fewest edges a river runs before it reaches the sea or joins another.</summary>
    public int ShortestRiver { get; init; } = 3;

    /// <summary>How many corners apart two rivers' sources, or a source and another river, must be.</summary>
    public int SourceSpacing { get; init; } = 3;

    /// <summary>How much each corner's height is nudged, which makes rivers wind across level ground instead of running straight.</summary>
    public double Meander { get; init; } = 0.02;

    /// <summary>Biomes no river rises in, though one may flow through them.</summary>
    public IReadOnlySet<BiomeType> NoSourceBiomes { get; init; } = new HashSet<BiomeType> { BiomeType.Desert, BiomeType.Ice };
}
