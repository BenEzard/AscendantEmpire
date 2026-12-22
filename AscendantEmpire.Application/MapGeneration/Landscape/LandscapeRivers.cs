using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.MapGeneration.Landscape;

/// <summary>
/// Where the campaign map's rivers run across the landscape, and how deep they are.
/// </summary>
/// <remarks>
/// <para>
/// A campaign river follows the edge between two tiles, so here it follows the line between two columns or rows of cells. Each river has a core that wanders from one side
/// of that line to the other, passing through both on the way so that it is never broken. A Medium river is its core. A Large river is its core, deep, with a shallow cell
/// on every side. A river that reaches the corner of a sea tile carries on through it to open water.
/// </para>
/// <para>
/// Every answer is worked out from the edges beside one cell, never from the Battle Map being generated, which is why the maps on both banks agree.
/// </para>
/// </remarks>
/// <param name="seed">The landscape seed.</param>
/// <param name="inner">How many cells a campaign tile is across.</param>
/// <param name="neighbourhood">The campaign tiles whose rivers to draw.</param>
internal sealed class LandscapeRivers(long seed, int inner, CampaignNeighbourhood neighbourhood)
{
    private const int _SHALLOW = -1;
    private const int _DEEP = -2;

    /// <summary>How far the widest river reaches from the line it follows.</summary>
    private const int _CELLS_EITHER_SIDE = 2;
    private const int _FURTHEST_BANK = 4;
    private const int _FURTHEST_REACH = _CELLS_EITHER_SIDE + _FURTHEST_BANK;
    private const int _BENDS_PER_TILE = 6;
    private const double _BOTH_SIDES_BELOW = 0.15;

    private enum CoreSide
    {
        Before,
        Both,
        After
    }

    /// <summary>
    /// The altitude of the river bed at a cell, or <see langword="null"/> where no river runs.
    /// </summary>
    internal int? GetDepth(int cellX, int cellY)
    {
        RiverWidth core = GetCoreWidth(cellX, cellY);

        if (core == RiverWidth.Large)
        {
            return _DEEP;
        }

        bool isLargeRiversEdge = GetCoreWidth(cellX - 1, cellY) == RiverWidth.Large
            || GetCoreWidth(cellX + 1, cellY) == RiverWidth.Large
            || GetCoreWidth(cellX, cellY - 1) == RiverWidth.Large
            || GetCoreWidth(cellX, cellY + 1) == RiverWidth.Large;

        return core == RiverWidth.Medium || isLargeRiversEdge ? _SHALLOW : null;
    }

    /// <summary>
    /// The highest a dry cell may stand, or <see langword="null"/> when no river is near enough to matter.
    /// </summary>
    /// <remarks>
    /// The limit is the distance to the nearest river cell, so it changes by at most one from cell to cell and can never introduce a cliff of its own.
    /// </remarks>
    internal int? GetBankLimit(int cellX, int cellY)
    {
        int fromSide = GetDistanceFromEdge(cellX);
        int fromTop = GetDistanceFromEdge(cellY);

        // Rivers keep to the edges of tiles, and to the diagonals where they run out to sea.
        if (Math.Min(fromSide, fromTop) >= _FURTHEST_REACH && Math.Abs(fromSide - fromTop) > _FURTHEST_REACH)
        {
            return null;
        }

        for (int distance = 1; distance <= _FURTHEST_BANK; distance++)
        {
            for (int across = -distance; across <= distance; across++)
            {
                int down = distance - Math.Abs(across);

                if (GetDepth(cellX + across, cellY + down) is not null || GetDepth(cellX + across, cellY - down) is not null)
                {
                    return distance;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// How many cells lie between a column or row and the nearer edge of its campaign tile.
    /// </summary>
    private int GetDistanceFromEdge(int cell)
    {
        int along = LandscapeMath.Modulo(cell, inner);

        return Math.Min(along, inner - 1 - along);
    }

    /// <summary>
    /// The widest river whose core covers a cell.
    /// </summary>
    private RiverWidth GetCoreWidth(int cellX, int cellY)
    {
        int tileX = LandscapeMath.FloorDivide(cellX, inner);
        int tileY = LandscapeMath.FloorDivide(cellY, inner);
        int column = LandscapeMath.Modulo(cellX, inner);
        int row = LandscapeMath.Modulo(cellY, inner);

        RiverWidth widest = RiverWidth.None;

        if (column == 0 || column == inner - 1)
        {
            int ownerX = column == 0 ? tileX - 1 : tileX;
            RiverWidth width = neighbourhood.GetEastRiver(ownerX, tileY);

            if (width != RiverWidth.None && IsCovered(GetSide(ownerX, tileY, RiverEdgeSide.East, row), isAfterLine: column == 0))
            {
                widest = width;
            }
        }

        if (row == 0 || row == inner - 1)
        {
            int ownerY = row == 0 ? tileY - 1 : tileY;
            RiverWidth width = neighbourhood.GetSouthRiver(tileX, ownerY);

            if (width > widest && IsCovered(GetSide(tileX, ownerY, RiverEdgeSide.South, column), isAfterLine: row == 0))
            {
                widest = width;
            }
        }

        RiverWidth mouth = GetMouthWidth(tileX, tileY, column, row);

        return mouth > widest ? mouth : widest;
    }

    /// <summary>
    /// The widest river that runs out to sea through a cell, on its way from a corner of a sea tile to that tile's centre.
    /// </summary>
    /// <remarks>
    /// Where sea and land tiles meet, the blended shore may lie either side of the corner, so a river that only reached the corner could stop short of the water. A sea
    /// tile's centre is always water. The way out runs along the edge between two sea tiles, or diagonally across a sea tile with land on both sides.
    /// </remarks>
    private RiverWidth GetMouthWidth(int tileX, int tileY, int column, int row)
    {
        bool isWestHalf = column * 2 < inner;
        bool isNorthHalf = row * 2 < inner;
        int fromSide = isWestHalf ? column : inner - 1 - column;
        int fromTop = isNorthHalf ? row : inner - 1 - row;

        if (fromSide != 0 && fromTop != 0 && Math.Abs(fromSide - fromTop) > 1)
        {
            return RiverWidth.None;
        }

        if (!neighbourhood.GetTile(tileX, tileY).IsSea)
        {
            return RiverWidth.None;
        }

        // The corner lies between these columns and rows of tiles.
        int west = isWestHalf ? tileX - 1 : tileX;
        int north = isNorthHalf ? tileY - 1 : tileY;

        RiverWidth river = (RiverWidth)Math.Max(
            Math.Max((int)neighbourhood.GetEastRiver(west, north), (int)neighbourhood.GetEastRiver(west, north + 1)),
            Math.Max((int)neighbourhood.GetSouthRiver(west, north), (int)neighbourhood.GetSouthRiver(west + 1, north)));

        if (river == RiverWidth.None)
        {
            return RiverWidth.None;
        }

        bool isSeaBeside = neighbourhood.GetTile(isWestHalf ? tileX - 1 : tileX + 1, tileY).IsSea;
        bool isSeaAboveOrBelow = neighbourhood.GetTile(tileX, isNorthHalf ? tileY - 1 : tileY + 1).IsSea;

        bool isOnTheWayOut = (isSeaBeside && fromSide == 0)
            || (isSeaAboveOrBelow && fromTop == 0)
            || (!isSeaBeside && !isSeaAboveOrBelow && Math.Abs(fromSide - fromTop) <= 1);

        return isOnTheWayOut ? river : RiverWidth.None;
    }

    private static bool IsCovered(CoreSide side, bool isAfterLine)
    {
        return side == CoreSide.Both || (side == CoreSide.After) == isAfterLine;
    }

    /// <summary>
    /// Which side of its line a river's core lies on, a given number of cells along the edge.
    /// </summary>
    private CoreSide GetSide(int ownerX, int ownerY, RiverEdgeSide edge, int cellAlong)
    {
        // Both sides at either end, so that edges meeting at a tile corner always touch.
        if (cellAlong == 0 || cellAlong == inner - 1)
        {
            return CoreSide.Both;
        }

        long edgeSeed = GetEdgeSeed(ownerX, ownerY, edge);
        CoreSide side = GetWander(edgeSeed, cellAlong);
        CoreSide next = GetWander(edgeSeed, cellAlong + 1);

        // Crossing the line takes a cell that covers both sides, or the river would only touch itself diagonally.
        bool isCrossing = side != CoreSide.Both && next != CoreSide.Both && side != next;

        return isCrossing ? CoreSide.Both : side;
    }

    private CoreSide GetWander(long edgeSeed, int cellAlong)
    {
        double along = (cellAlong + 0.5) / inner * _BENDS_PER_TILE;
        int bend = (int)along;
        double offset = along - bend;
        double from = GetBend(edgeSeed, bend);
        double wander = from + ((GetBend(edgeSeed, bend + 1) - from) * offset * offset * (3 - (2 * offset)));

        return wander < -_BOTH_SIDES_BELOW ? CoreSide.Before : wander > _BOTH_SIDES_BELOW ? CoreSide.After : CoreSide.Both;
    }

    private static double GetBend(long edgeSeed, int bend)
    {
        return (LandscapeMath.Hash(edgeSeed, bend, 0) / (double)ulong.MaxValue * 2) - 1;
    }

    private long GetEdgeSeed(int ownerX, int ownerY, RiverEdgeSide edge)
    {
        // Wrapped, so that an edge has one name whichever side of the map it is reached from.
        int x = LandscapeMath.Modulo(ownerX, neighbourhood.Geometry.Width);
        int y = LandscapeMath.Modulo(ownerY, neighbourhood.Geometry.Height);

        return unchecked((long)LandscapeMath.Hash(seed, (x * 2) + (int)edge, y));
    }
}
