namespace AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;

/// <summary>
/// What a Unit sees from one tile of a battle map, as positions in row order. Its own is always in both.
/// </summary>
/// <param name="Explored">The ground in view.</param>
/// <param name="Watched">The part of that ground where it also sees enemies.</param>
internal sealed record BattleSight(IReadOnlyList<int> Explored, IReadOnlyList<int> Watched);
