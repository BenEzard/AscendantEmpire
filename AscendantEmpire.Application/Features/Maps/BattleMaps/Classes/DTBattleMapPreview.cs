using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;

/// <summary>
/// A generated Battle Map that has not been saved.
/// </summary>
/// <param name="Size">The width and height of the map in tiles.</param>
/// <param name="Seed">The seed asked for, as text because a JavaScript number cannot hold every seed exactly.</param>
/// <param name="Tiles">Every tile, row by row from the north-west corner.</param>
public sealed record DTBattleMapPreview(int Size, string Seed, IReadOnlyList<DTBattleMapPreviewTile> Tiles);

public readonly record struct DTBattleMapPreviewTile(int X, int Y, int AltitudeLevel, BiomeType BiomeTypeId, BattleMapBiomeType BattleMapBiomeTypeId);
