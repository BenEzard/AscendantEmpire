using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.MapGeneration.Landscape;

/// <summary>
/// How wooded one campaign tile is.
/// </summary>
/// <param name="Coverage">The timber left as a share of the most the tile can hold: 0 is felled bare, and 1 or more is full.</param>
internal readonly record struct TreeCover(BiomeType Biome, double Coverage);
