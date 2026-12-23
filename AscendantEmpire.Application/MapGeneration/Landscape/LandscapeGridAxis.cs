namespace AscendantEmpire.Application.MapGeneration.Landscape;

/// <summary>
/// One direction across a landscape cut into squares of <paramref name="Spacing"/> cells, each of which may hold one patch reaching up to <paramref name="Reach"/> cells
/// from its centre. It wraps after <paramref name="Period"/> cells when it has one.
/// </summary>
/// <remarks>
/// On a wrapping axis the squares are counted from the start of the map, and the last may be short. <paramref name="Reach"/> must not exceed <paramref name="Spacing"/>.
/// </remarks>
internal readonly record struct LandscapeGridAxis(int Cell, int? Period, int Spacing, int Reach)
{
    private const int _SQUARE_SEARCH = 2;

    private int Position => Period is { } period ? LandscapeMath.Modulo(Cell, period) : Cell;

    private int SquareCount => Period is { } period ? (period + Spacing - 1) / Spacing : 0;

    /// <summary>
    /// The squares whose patch could reach this cell. A short square at a wrap is why it searches two squares each way.
    /// </summary>
    public IEnumerable<int> GetSquaresNearby()
    {
        int square = LandscapeMath.FloorDivide(Position, Spacing);
        IEnumerable<int> squares = Enumerable.Range(square - _SQUARE_SEARCH, (_SQUARE_SEARCH * 2) + 1);
        int squareCount = SquareCount;

        return Period is null ? squares : squares.Select(nearby => LandscapeMath.Modulo(nearby, squareCount)).Distinct();
    }

    /// <summary>
    /// How far this cell lies from the square's patch centre, or null when it is beyond the patch's reach.
    /// </summary>
    public int? GetOffsetFromCentre(int square, double centreDraw)
    {
        int first = square * Spacing;
        int width = Period is { } period ? Math.Min(Spacing, period - first) : Spacing;
        int centre = first + (int)(centreDraw * width);
        int offset = Position - centre;

        if (Period is { } wrap)
        {
            offset = LandscapeMath.Modulo(offset + Reach, wrap) - Reach;
        }

        return Math.Abs(offset) <= Reach ? offset : null;
    }
}
