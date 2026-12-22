namespace AscendantEmpire.Application.MapGeneration.Landscape;

/// <summary>
/// A point in the landscape: a campaign tile, and how far across it.
/// </summary>
/// <remarks>
/// The tile and the fraction are kept apart rather than added together so that the same point reached from either side of a wrapping edge is described by identical numbers.
/// The tile may lie off the map; whoever reads it decides what that means.
/// </remarks>
internal readonly record struct LandscapePosition(int TileX, int TileY, double FractionX, double FractionY)
{
    /// <summary>
    /// The four campaign tiles whose centres surround a point: <paramref name="Left"/> and the column after it, and <paramref name="Top"/> and the row below it.
    /// </summary>
    /// <param name="AcrossX">How far the point is towards the right-hand centres, eased at both ends.</param>
    /// <param name="AcrossY">How far the point is towards the lower centres, eased at both ends.</param>
    internal readonly record struct Surroundings(int Left, int Top, double AcrossX, double AcrossY);

    internal Surroundings GetSurroundings()
    {
        (int left, double acrossX) = GetSpan(TileX, FractionX);
        (int top, double acrossY) = GetSpan(TileY, FractionY);

        return new Surroundings(left, top, acrossX, acrossY);
    }

    /// <summary>
    /// The tile whose centre comes before a point, and how far the point is towards the next one.
    /// </summary>
    private static (int Tile, double Across) GetSpan(int tile, double fraction)
    {
        return fraction < 0.5 ? (tile - 1, LandscapeMath.Ease(fraction + 0.5)) : (tile, LandscapeMath.Ease(fraction - 0.5));
    }

    /// <summary>
    /// The centre of a cell.
    /// </summary>
    /// <param name="cellX">The cell's column, where a cell is one battle tile and cells are numbered across the whole campaign map.</param>
    /// <param name="cellY">The cell's row.</param>
    /// <param name="inner">How many cells a campaign tile is across.</param>
    internal static LandscapePosition FromCell(int cellX, int cellY, int inner)
    {
        return new LandscapePosition(
            TileX: LandscapeMath.FloorDivide(cellX, inner),
            TileY: LandscapeMath.FloorDivide(cellY, inner),
            FractionX: (LandscapeMath.Modulo(cellX, inner) + 0.5) / inner,
            FractionY: (LandscapeMath.Modulo(cellY, inner) + 0.5) / inner);
    }
}
