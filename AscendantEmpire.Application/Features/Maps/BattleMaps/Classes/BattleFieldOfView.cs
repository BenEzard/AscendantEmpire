using AscendantEmpire.Application.Helpers.ScaledNumerics;

namespace AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;

/// <summary>
/// Works out how far a Unit sees on a battle map, and which tiles it can see.
/// </summary>
/// <remarks>
/// Separate from the campaign map's field of view, whose rules differ: a battle map has heights and trees to see past, and does not wrap.
/// </remarks>
internal static class BattleFieldOfView
{
    /// <summary>
    /// How many levels a tree adds to the top of its tile.
    /// </summary>
    internal const int TREE_HEIGHT = 2;

    /// <summary>
    /// The rise, in levels, that hides troops on top from anyone below it.
    /// </summary>
    internal const int CLIFF_HEIGHT = 3;

    /// <summary>
    /// How many tiles of range each level above the viewer uses up.
    /// </summary>
    internal const int LOOKING_UP_COST = 2;

    /// <summary>
    /// The highest Sight that the vision checks accept, in whole points.
    /// </summary>
    internal const int MAXIMUM_CHECKED_SIGHT = 1_000;

    /// <summary>
    /// How many battle tiles a Unit sees. The one place where night and weather will reduce Sight.
    /// </summary>
    /// <param name="sightRaw">The Unit's Sight, scaled as it is stored.</param>
    /// <param name="multiplier">Battle tiles per point of Sight.</param>
    /// <param name="altitude">The height of the ground it stands on. Ground below 0 takes nothing away.</param>
    internal static int GetRange(long sightRaw, int multiplier, int altitude)
    {
        long sightTiles = Math.Max(0, sightRaw * multiplier / ScaledAmount.Scale);

        return (int)Math.Min(int.MaxValue, sightTiles + Math.Max(0, altitude));
    }

    /// <summary>
    /// What a Unit standing on <paramref name="position"/> sees.
    /// </summary>
    /// <param name="range">From <see cref="GetRange"/>, so it includes the bonus for the height of that tile.</param>
    internal static BattleSight GetSight(BattleSightGrid grid, int position, int range)
    {
        int fromX = position % grid.Size;
        int fromY = position / grid.Size;

        // Clipped to the map first, so a very long range cannot overflow.
        int reach = Math.Clamp(range, 0, grid.Size);
        int lastX = Math.Min(grid.Size - 1, fromX + reach);
        int lastY = Math.Min(grid.Size - 1, fromY + reach);

        List<int> explored = [];
        List<int> watched = [];

        for (int y = Math.Max(0, fromY - reach); y <= lastY; y++)
        {
            for (int x = Math.Max(0, fromX - reach); x <= lastX; x++)
            {
                if (!HasLineOfSight(grid, fromX, fromY, x, y))
                {
                    continue;
                }

                int target = (y * grid.Size) + x;
                explored.Add(target);

                if (IsWatched(grid, fromX, fromY, x, y, range))
                {
                    watched.Add(target);
                }
            }
        }

        return new BattleSight(explored, watched);
    }

    /// <summary>
    /// Whether an enemy on a tile in view would be seen. Only ground above the viewer can hide one.
    /// </summary>
    private static bool IsWatched(BattleSightGrid grid, int fromX, int fromY, int targetX, int targetY, int range)
    {
        int steps = Math.Max(Math.Abs(targetX - fromX), Math.Abs(targetY - fromY));
        int fromSurface = GetSurface(grid, (fromY * grid.Size) + fromX);
        int targetSurface = GetSurface(grid, (targetY * grid.Size) + targetX);

        if (targetSurface <= fromSurface)
        {
            return true;
        }

        // The height bonus is for seeing out and down, so it is taken back off when looking up.
        if (steps + (LOOKING_UP_COST * (targetSurface - fromSurface)) > range - fromSurface)
        {
            return false;
        }

        (int lowX, int highX) = GetCrossed(fromX, targetX, steps - 1, steps);
        (int lowY, int highY) = GetCrossed(fromY, targetY, steps - 1, steps);
        int approach = Math.Max(GetSurface(grid, (lowY * grid.Size) + lowX), GetSurface(grid, (highY * grid.Size) + highX));

        return targetSurface - Math.Max(fromSurface, approach) < CLIFF_HEIGHT;
    }

    /// <remarks>
    /// Eyes and targets are half a level above their tiles' <see cref="GetSurface">surfaces</see>. Whole numbers throughout, so the answer is the same from both ends.
    /// </remarks>
    private static bool HasLineOfSight(BattleSightGrid grid, int fromX, int fromY, int targetX, int targetY)
    {
        int steps = Math.Max(Math.Abs(targetX - fromX), Math.Abs(targetY - fromY));
        int fromEye = (2 * GetSurface(grid, (fromY * grid.Size) + fromX)) + 1;
        int targetEye = (2 * GetSurface(grid, (targetY * grid.Size) + targetX)) + 1;

        for (int step = 1; step < steps; step++)
        {
            // Both sides are multiplied by 2 * steps, which keeps the half levels and the slope whole.
            int line = (fromEye * (steps - step)) + (targetEye * step);

            (int lowX, int highX) = GetCrossed(fromX, targetX, step, steps);
            (int lowY, int highY) = GetCrossed(fromY, targetY, step, steps);

            // At most one axis differs: the longer one always lands on a whole tile.
            if (2 * steps * GetTop(grid, lowX, lowY) >= line && 2 * steps * GetTop(grid, highX, highY) >= line)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// The tiles the line crosses on one axis: the same one twice, or both neighbours when it passes exactly between them.
    /// </summary>
    private static (int Low, int High) GetCrossed(int from, int target, int step, int steps)
    {
        int travelled = (target - from) * step;
        int low = travelled / steps;
        int remainder = travelled % steps;

        // Division rounds towards zero, and this has to round down whichever way the line runs.
        if (remainder < 0)
        {
            low--;
            remainder += steps;
        }

        return (2 * remainder).CompareTo(steps) switch
        {
            < 0 => (from + low, from + low),
            > 0 => (from + low + 1, from + low + 1),
            _ => (from + low, from + low + 1)
        };
    }

    private static int GetTop(BattleSightGrid grid, int x, int y)
    {
        int position = (y * grid.Size) + x;

        return GetSurface(grid, position) + (grid.Trees[position] ? TREE_HEIGHT : 0);
    }

    /// <summary>
    /// The height a tile is seen at. Water counts as level with the ground, so a flat shore never hides it.
    /// </summary>
    private static int GetSurface(BattleSightGrid grid, int position) => Math.Max(0, grid.Altitudes[position]);
}
