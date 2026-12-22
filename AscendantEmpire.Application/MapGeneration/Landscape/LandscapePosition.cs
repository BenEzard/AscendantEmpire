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
