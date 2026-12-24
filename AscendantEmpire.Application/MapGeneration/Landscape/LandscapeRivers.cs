using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.MapGeneration.Landscape;

/// <summary>
/// Where the campaign map's rivers run across the landscape, and how deep they are.
/// </summary>
/// <remarks>
/// <para>
/// A campaign river follows the edge between two tiles, so here it follows the line between two columns or rows of cells. Each river has a core that wanders from one side
/// of that line to the other, passing through both on the way so that it is never broken. A river that reaches the corner of a sea tile carries on through it to open water.
/// </para>
/// <para>
/// A Medium river is its core, which covers both sides of the line most of the way and narrows to one only at its bends, so it never reaches the outermost row of either
/// Battle Map's border. A Large river is its core, deep, with a ring of cells around it: shallow along <see cref="SHALLOWS_CHANCE"/> of edges, and deep along the rest. Land
/// beside deep water stands no higher than Ground, so neither kind of bank is a cliff.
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

    /// <summary>How close to its line a core's wander must stay to cover both sides. A Medium river's is wide, so it narrows only at its bends.</summary>
    private const double _LARGE_BOTH_SIDES_BELOW = 0.15;
    private const double _MEDIUM_BOTH_SIDES_BELOW = 0.75;

    /// <summary>How likely a Large river's edge is to have shallows either side of its deep channel. The rest are deep from bank to bank.</summary>
    internal const double SHALLOWS_CHANCE = 0.3;

    private enum CoreSide
    {
        Before,
        Both,
        After
    }

    /// <summary>The widest river whose core covers a cell, and whether that river has shallows beside its deep channel.</summary>
    private readonly record struct Core(RiverWidth Width, bool HasShallows);

    /// <summary>
    /// The altitude of the river bed at a cell, or <see langword="null"/> where no river runs.
    /// </summary>
    internal int? GetDepth(int cellX, int cellY)
    {
        Core core = GetCore(cellX, cellY);

        if (core.Width == RiverWidth.Large)
        {
            return _DEEP;
        }

        if (core.Width == RiverWidth.Medium)
        {
            return _SHALLOW;
        }

        Core[] beside = [GetCore(cellX - 1, cellY), GetCore(cellX + 1, cellY), GetCore(cellX, cellY - 1), GetCore(cellX, cellY + 1)];

        if (!beside.Any(next => next.Width == RiverWidth.Large))
        {
            return null;
        }

        return beside.Any(next => next.Width == RiverWidth.Large && next.HasShallows) ? _SHALLOW : _DEEP;
    }

    /// <summary>
    /// The highest a dry cell may stand, or <see langword="null"/> when no river is near enough to matter.
    /// </summary>
    /// <remarks>
    /// The limit is the distance to the nearest river cell, one less from deep water so the bank beside it is at most Ground. Either way it changes by at most one from cell
    /// to cell and can never introduce a cliff of its own.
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
            bool isRiverAtDistance = false;

            for (int across = -distance; across <= distance; across++)
            {
                int down = distance - Math.Abs(across);
                int? below = GetDepth(cellX + across, cellY + down);
                int? above = GetDepth(cellX + across, cellY - down);

                if (below == _DEEP || above == _DEEP)
                {
                    return distance - 1;
                }

                isRiverAtDistance |= below is not null || above is not null;
            }

            if (isRiverAtDistance)
            {
                return distance;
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

    private Core GetCore(int cellX, int cellY)
    {
        int tileX = LandscapeMath.FloorDivide(cellX, inner);
        int tileY = LandscapeMath.FloorDivide(cellY, inner);
        int column = LandscapeMath.Modulo(cellX, inner);
        int row = LandscapeMath.Modulo(cellY, inner);

        Core widest = new(RiverWidth.None, HasShallows: false);

        if (column == 0 || column == inner - 1)
        {
            int ownerX = column == 0 ? tileX - 1 : tileX;
            RiverWidth width = neighbourhood.GetEastRiver(ownerX, tileY);

            if (width != RiverWidth.None && IsCovered(GetSide(ownerX, tileY, RiverEdgeSide.East, row, width), isAfterLine: column == 0))
            {
                widest = new Core(width, HasShallows(ownerX, tileY, RiverEdgeSide.East));
            }
        }

        if (row == 0 || row == inner - 1)
        {
            int ownerY = row == 0 ? tileY - 1 : tileY;
            RiverWidth width = neighbourhood.GetSouthRiver(tileX, ownerY);

            if (width > widest.Width && IsCovered(GetSide(tileX, ownerY, RiverEdgeSide.South, column, width), isAfterLine: row == 0))
            {
                widest = new Core(width, HasShallows(tileX, ownerY, RiverEdgeSide.South));
            }
        }

        RiverWidth mouth = GetMouthWidth(tileX, tileY, column, row);

        return mouth > widest.Width ? new Core(mouth, HasShallows: true) : widest;
    }

    private bool HasShallows(int ownerX, int ownerY, RiverEdgeSide edge)
    {
        // Bends draw from non-negative indices, so -1 is this edge's own draw.
        return LandscapeMath.Hash(GetEdgeSeed(ownerX, ownerY, edge), -1, 0) / (double)ulong.MaxValue < SHALLOWS_CHANCE;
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
    private CoreSide GetSide(int ownerX, int ownerY, RiverEdgeSide edge, int cellAlong, RiverWidth width)
    {
        // Both sides at either end, so that edges meeting at a tile corner always touch.
        if (cellAlong == 0 || cellAlong == inner - 1)
        {
            return CoreSide.Both;
        }

        long edgeSeed = GetEdgeSeed(ownerX, ownerY, edge);
        double bothSidesBelow = width == RiverWidth.Medium ? _MEDIUM_BOTH_SIDES_BELOW : _LARGE_BOTH_SIDES_BELOW;
        CoreSide side = GetWander(edgeSeed, cellAlong, bothSidesBelow);
        CoreSide next = GetWander(edgeSeed, cellAlong + 1, bothSidesBelow);

        // Crossing the line takes a cell that covers both sides, or the river would only touch itself diagonally.
        bool isCrossing = side != CoreSide.Both && next != CoreSide.Both && side != next;

        return isCrossing ? CoreSide.Both : side;
    }

    private CoreSide GetWander(long edgeSeed, int cellAlong, double bothSidesBelow)
    {
        double along = (cellAlong + 0.5) / inner * _BENDS_PER_TILE;
        int bend = (int)along;
        double offset = along - bend;
        double from = GetBend(edgeSeed, bend);
        double wander = from + ((GetBend(edgeSeed, bend + 1) - from) * offset * offset * (3 - (2 * offset)));

        return wander < -bothSidesBelow ? CoreSide.Before : wander > bothSidesBelow ? CoreSide.After : CoreSide.Both;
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
