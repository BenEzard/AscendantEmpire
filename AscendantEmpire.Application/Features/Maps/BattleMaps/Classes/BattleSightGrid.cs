namespace AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;

/// <summary>
/// The ground of a battle map, as far as seeing across it is concerned.
/// </summary>
/// <param name="Size">The map's width and height in tiles.</param>
/// <param name="Altitudes">Each tile's height, in row order: <c>(y * Size) + x</c>.</param>
/// <param name="Trees">Whether each tile has a tree on it, in the same order.</param>
internal sealed record BattleSightGrid(int Size, IReadOnlyList<int> Altitudes, IReadOnlyList<bool> Trees);
