using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.Maps.Biomes.Classes;

/// <summary>
/// One modifier to a tile yield, or the sum of several with the same target.
/// </summary>
/// <param name="Biome">The biome it applies to, or <see langword="null"/> for every biome.</param>
/// <param name="FlatValue">Scaled by <c>ScaledAmount.Scale</c>.</param>
/// <param name="PercentValue">Scaled by <c>ScaledPercent.Scale</c>.</param>
internal sealed record YieldModifier(TileResource Resource, BiomeType? Biome, long FlatValue, long PercentValue);

/// <summary>
/// One modifier to the workers a tile needs, or the sum of several with the same target.
/// </summary>
/// <inheritdoc cref="YieldModifier" path="/param"/>
internal sealed record LabourModifier(BiomeType? Biome, long FlatValue, long PercentValue);
