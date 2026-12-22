using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.MapGeneration.Landscape;

/// <summary>
/// Where ranges run across the landscape, and how they raise the ground.
/// </summary>
/// <remarks>
/// <para>
/// A high tile is Hilly or Mountainous. Two that touch may be joined by a ridge, usually when they stand in a line, and by chance inside a block. Tiles with no ridge keep their
/// rounded hills.
/// </para>
/// <para>
/// A join depends only on its two tiles and the tiles that touch both. All of those are neighbours of either end, so each end can work the join out alone and get the same
/// answer, which is why neighbouring Battle Maps agree about it.
/// </para>
/// </remarks>
/// <param name="seed">The landscape seed.</param>
/// <param name="inner">How many cells a campaign tile is across.</param>
/// <param name="neighbourhood">The campaign tiles to run ranges between.</param>
internal sealed class LandscapeRanges(long seed, int inner, CampaignNeighbourhood neighbourhood)
{
    private const double _LINE_CHANCE = 0.92;
    private const double _CUT_CORNER_CHANCE = 0.12;
    private const double _ALONG_AREA_CHANCE = 0.7;
    private const double _STRAY_CHANCE = 0.02;
    private const double _ROUNDED_AREA_CHANCE = 0.55;
    private const double _SECOND_PASS_CHANCE = 0.2;
    private const double _LONE_RIDGE_CHANCE = 0.2;

    /// <summary>How many campaign tiles across the areas are that share a direction.</summary>
    private const int _AREA_SIZE = 3;

    /// <summary>How far from its tile's centre a ridge may pass, on each axis.</summary>
    private const double _FURTHEST_FROM_CENTRE = 0.22;

    private const double _LONE_HALF_WIDTH = 0.17;
    private const double _LONE_TAPER = 0.3;

    /// <summary>The widest a corner join may reach. Any wider, and it would touch ground whose surrounding tiles do not include either of its ends.</summary>
    private const double _WIDEST_CORNER_JOIN = 0.26;

    private const double _BEND = 0.09;
    private const int _BEND_FEATURES = 2;
    private const int _BEND_OCTAVES = 2;
    private const int _SPUR_FEATURES = 4;
    private const int _SPUR_OCTAVES = 2;

    private const int _STEEP_FEATURES = 3;
    private const double _STEEP_BELOW = 0.62;
    private const double _STEEP_DROP = 0.85;
    private const double _GENTLE_NEAR_PASS = 0.13;

    private const double _PASS_HALF_WIDTH = 0.06;
    private const double _PASS_HALF_WIDTH_IN_CELLS = 1.5;

    // Keeps these draws apart from everything else the seed is used for.
    private const int _DRAW_LAYER = -1;

    // The four directions a join can run from its first tile. The other four are the same joins seen from the other end.
    private static readonly (int X, int Y)[] _DIRECTIONS = [(1, 0), (-1, 1), (0, 1), (1, 1)];

    // Layers 1 to 5 belong to LandscapeTerrain, and 6 to LandscapeTrees.
    private readonly LandscapeNoise _bendNoiseX = LandscapeNoise.ForLayer(seed, 7, neighbourhood.Geometry);
    private readonly LandscapeNoise _bendNoiseY = LandscapeNoise.ForLayer(seed, 8, neighbourhood.Geometry);
    private readonly LandscapeNoise _spurNoise = LandscapeNoise.ForLayer(seed, 9, neighbourhood.Geometry);
    private readonly LandscapeNoise _steepNoise = LandscapeNoise.ForLayer(seed, 10, neighbourhood.Geometry);
    private readonly Dictionary<(int TileX, int TileY), IReadOnlyList<Ridge>> _ridgesByTile = [];

    private enum Draw
    {
        PointX,
        PointY,
        Height,
        HalfWidth,
        Lean,
        AreaIsRounded,
        AreaDirection,
        LoneRidge,
        LoneAngle,
        LoneLength,
        LonePass,
        Join,
        SecondPass,
        FirstPassPosition,
        SecondPassPosition,
        SteepSide
    }

    /// <summary>One end of a ridge, in campaign tiles from the north-west corner of the tile that was asked about.</summary>
    internal readonly record struct RidgeEnd(double X, double Y, double Height, double HalfWidth);

    /// <param name="Start">The end the ridge is measured from.</param>
    /// <param name="End">The other end.</param>
    /// <param name="Passes">Where the passes are, as fractions of the way from start to end.</param>
    /// <param name="IsCorner">Whether it joins two tiles that only meet at a corner.</param>
    /// <param name="IsLone">Whether it stands on one tile and joins nothing, so it tapers at both ends.</param>
    /// <param name="IsSteepOnRight">Which side has the cliffs, looking from start to end.</param>
    internal sealed record Ridge(RidgeEnd Start, RidgeEnd End, IReadOnlyList<double> Passes, bool IsCorner, bool IsLone, bool IsSteepOnRight);

    /// <param name="Height">How high a range stands here, or 0 where there is none.</param>
    /// <param name="PassStrength">How far this is into a pass, from 0 to 1.</param>
    internal readonly record struct RangeEffect(double Height, double PassStrength);

    /// <summary>
    /// The ridges with an end on a tile.
    /// </summary>
    internal IReadOnlyList<Ridge> GetRidges(int tileX, int tileY)
    {
        if (!_ridgesByTile.TryGetValue((tileX, tileY), out IReadOnlyList<Ridge>? ridges))
        {
            ridges = FindRidges(tileX, tileY);
            _ridgesByTile[(tileX, tileY)] = ridges;
        }

        return ridges;
    }

    /// <summary>
    /// How far a tile's ground gives way to foothills, from 0 for rounded hills up to 1. Only Hilly tiles do.
    /// </summary>
    internal double GetLean(int tileX, int tileY)
    {
        if (!IsHilly(tileX, tileY))
        {
            return 0;
        }

        int ridgeCount = GetRidges(tileX, tileY).Count;

        return ridgeCount == 0 ? 0 : (ridgeCount == 1 ? 0.55 : 0.8) + (0.2 * GetDraw(Draw.Lean, tileX, tileY));
    }

    /// <summary>
    /// What the ranges do to a point, taking the strongest where several meet.
    /// </summary>
    internal RangeEffect GetEffect(LandscapePosition position)
    {
        LandscapePosition.Surroundings around = position.GetSurroundings();
        (int X, int Y)[] tiles = [(around.Left, around.Top), (around.Left + 1, around.Top), (around.Left, around.Top + 1), (around.Left + 1, around.Top + 1)];

        if (tiles.All(tile => GetRidges(tile.X, tile.Y).Count == 0))
        {
            return default;
        }

        double bentX = position.FractionX + (_BEND * _bendNoiseX.Sample(position, _BEND_FEATURES, _BEND_OCTAVES));
        double bentY = position.FractionY + (_BEND * _bendNoiseY.Sample(position, _BEND_FEATURES, _BEND_OCTAVES));
        double spur = Math.Clamp(1 - (2.2 * Math.Abs(_spurNoise.Sample(position, _SPUR_FEATURES, _SPUR_OCTAVES))), 0, 1);
        double spread = 0.6 + (1.1 * spur);
        double steepness = Math.Clamp((_steepNoise.Sample(position, _STEEP_FEATURES) + 0.15) * 5, 0, 1);

        double height = 0;
        double passStrength = 0;

        foreach ((int tileX, int tileY) in tiles)
        {
            foreach (Ridge ridge in GetRidges(tileX, tileY))
            {
                RangeEffect effect = GetRidgeEffect(ridge, position.TileX - tileX + bentX, position.TileY - tileY + bentY, spread, steepness);

                height = Math.Max(height, effect.Height);
                passStrength = Math.Max(passStrength, effect.PassStrength);
            }
        }

        return new RangeEffect(height, passStrength);
    }

    /// <param name="ridge">The ridge.</param>
    /// <param name="x">Where the point is, measured from the same corner as the ridge.</param>
    /// <param name="y">As <paramref name="x"/>, down the map.</param>
    /// <param name="spread">How much wider or narrower than usual the ridge is here, which gives it spurs.</param>
    /// <param name="steepness">How much of the ridge's steep side falls away here, from 0 to 1.</param>
    private RangeEffect GetRidgeEffect(Ridge ridge, double x, double y, double spread, double steepness)
    {
        double lengthX = ridge.End.X - ridge.Start.X;
        double lengthY = ridge.End.Y - ridge.Start.Y;
        double length = Math.Sqrt((lengthX * lengthX) + (lengthY * lengthY));
        double projected = (((x - ridge.Start.X) * lengthX) + ((y - ridge.Start.Y) * lengthY)) / (length * length);
        double along = Math.Clamp(projected, 0, 1);
        double offsetX = x - ridge.Start.X - (along * lengthX);
        double offsetY = y - ridge.Start.Y - (along * lengthY);
        double distance = Math.Sqrt((offsetX * offsetX) + (offsetY * offsetY));

        double width = Blend(ridge.Start.HalfWidth, ridge.End.HalfWidth, along) * spread;

        if (ridge.IsCorner)
        {
            width = Math.Min(width, _WIDEST_CORNER_JOIN);
        }

        if (distance >= width)
        {
            return default;
        }

        double nearness = 1 - (distance / width);
        double fromPass = ridge.Passes.Min(pass => Math.Abs(projected - pass)) * length;
        double profile = nearness;

        // Rows run down the map, so a positive cross product is to the right of the ridge.
        bool isOnRight = (lengthX * offsetY) - (lengthY * offsetX) > 0;

        if (isOnRight == ridge.IsSteepOnRight && nearness < _STEEP_BELOW && fromPass > _GENTLE_NEAR_PASS)
        {
            profile *= 1 - (_STEEP_DROP * steepness);
        }

        double height = Blend(ridge.Start.Height, ridge.End.Height, along) * Math.Min(1, 1.15 * profile);

        if (ridge.IsLone)
        {
            height *= LandscapeMath.Ease(Math.Min(along, 1 - along) * length / _LONE_TAPER);
        }

        double passHalfWidth = Math.Max(_PASS_HALF_WIDTH, _PASS_HALF_WIDTH_IN_CELLS / inner);

        // Fades out towards the foot of the ridge, so that the pass never cuts a cliff of its own.
        double passStrength = (1 - LandscapeMath.Ease((fromPass - (passHalfWidth / 2)) / passHalfWidth)) * LandscapeMath.Ease(2.5 * nearness);

        return new RangeEffect(height, passStrength);
    }

    private List<Ridge> FindRidges(int tileX, int tileY)
    {
        List<Ridge> ridges = [];

        if (!IsHigh(tileX, tileY))
        {
            return ridges;
        }

        for (int direction = 0; direction < _DIRECTIONS.Length; direction++)
        {
            (int stepX, int stepY) = _DIRECTIONS[direction];

            if (IsJoined(tileX, tileY, direction))
            {
                ridges.Add(CreateJoin(tileX, tileY, direction));
            }

            if (IsJoined(tileX - stepX, tileY - stepY, direction))
            {
                Ridge ridge = CreateJoin(tileX - stepX, tileY - stepY, direction);
                ridges.Add(ridge with { Start = Shift(ridge.Start, -stepX, -stepY), End = Shift(ridge.End, -stepX, -stepY) });
            }
        }

        bool isAlone = _DIRECTIONS.All(step => !IsHigh(tileX + step.X, tileY + step.Y) && !IsHigh(tileX - step.X, tileY - step.Y));

        if (isAlone && IsHilly(tileX, tileY) && GetDraw(Draw.LoneRidge, tileX, tileY) < _LONE_RIDGE_CHANCE)
        {
            ridges.Add(CreateLoneRidge(tileX, tileY));
        }

        return ridges;
    }

    /// <summary>
    /// Whether a ridge joins a tile to the one a step away from it.
    /// </summary>
    /// <remarks>
    /// Must read nothing but the two tiles and the ones that touch both, or the two ends could disagree.
    /// </remarks>
    private bool IsJoined(int tileX, int tileY, int direction)
    {
        (int stepX, int stepY) = _DIRECTIONS[direction];
        int endX = tileX + stepX;
        int endY = tileY + stepY;

        if (!IsHigh(tileX, tileY) || !IsHigh(endX, endY) || (!IsHilly(tileX, tileY) && !IsHilly(endX, endY)))
        {
            return false;
        }

        bool isCorner = stepX != 0 && stepY != 0;
        (int X, int Y)[] shared = isCorner
            ? [(endX, tileY), (tileX, endY)]
            : [(tileX - stepY, tileY - stepX), (tileX + stepY, tileY + stepX), (endX - stepY, endY - stepX), (endX + stepY, endY + stepX)];

        double chance = shared.Count(tile => IsHigh(tile.X, tile.Y)) switch
        {
            0 => _LINE_CHANCE,
            1 when isCorner => _CUT_CORNER_CHANCE,
            1 => (_LINE_CHANCE + GetBlockChance(tileX, tileY, direction)) / 2,
            _ => GetBlockChance(tileX, tileY, direction)
        };

        return GetDraw(Draw.Join, tileX, tileY, direction) < chance;
    }

    /// <summary>
    /// The chance of a join inside a block of high tiles, where each area has a direction its ranges run in, or is left to rounded hills.
    /// </summary>
    private double GetBlockChance(int tileX, int tileY, int direction)
    {
        int areaX = LandscapeMath.Modulo(tileX, neighbourhood.Geometry.Width) / _AREA_SIZE;
        int areaY = LandscapeMath.Modulo(tileY, neighbourhood.Geometry.Height) / _AREA_SIZE;

        if (GetDraw(Draw.AreaIsRounded, areaX, areaY) < _ROUNDED_AREA_CHANCE)
        {
            return _STRAY_CHANCE;
        }

        int areaDirection = Math.Min((int)(GetDraw(Draw.AreaDirection, areaX, areaY) * _DIRECTIONS.Length), _DIRECTIONS.Length - 1);

        return areaDirection == direction ? _ALONG_AREA_CHANCE : _STRAY_CHANCE;
    }

    private Ridge CreateJoin(int tileX, int tileY, int direction)
    {
        (int stepX, int stepY) = _DIRECTIONS[direction];
        double first = GetDraw(Draw.FirstPassPosition, tileX, tileY, direction);

        double[] passes = GetDraw(Draw.SecondPass, tileX, tileY, direction) < _SECOND_PASS_CHANCE
            ? [Blend(0.18, 0.36, first), Blend(0.64, 0.82, GetDraw(Draw.SecondPassPosition, tileX, tileY, direction))]
            : [Blend(0.25, 0.75, first)];

        return new Ridge(
            Start: GetRidgeEnd(tileX, tileY),
            End: Shift(GetRidgeEnd(tileX + stepX, tileY + stepY), stepX, stepY),
            Passes: passes,
            IsCorner: stepX != 0 && stepY != 0,
            IsLone: false,
            IsSteepOnRight: GetDraw(Draw.SteepSide, tileX, tileY, direction) < 0.5);
    }

    private Ridge CreateLoneRidge(int tileX, int tileY)
    {
        RidgeEnd middle = GetRidgeEnd(tileX, tileY) with { HalfWidth = _LONE_HALF_WIDTH };
        (double sin, double cos) = Math.SinCos(Math.PI * GetDraw(Draw.LoneAngle, tileX, tileY));
        double halfLength = Blend(0.2, 0.32, GetDraw(Draw.LoneLength, tileX, tileY));

        return new Ridge(
            Start: Shift(middle, -halfLength * cos, -halfLength * sin),
            End: Shift(middle, halfLength * cos, halfLength * sin),
            Passes: [Blend(0.35, 0.65, GetDraw(Draw.LonePass, tileX, tileY))],
            IsCorner: false,
            IsLone: true,
            IsSteepOnRight: GetDraw(Draw.SteepSide, tileX, tileY) < 0.5);
    }

    /// <summary>
    /// The point on a tile that all its ridges run through, measured from the tile's own corner.
    /// </summary>
    private RidgeEnd GetRidgeEnd(int tileX, int tileY)
    {
        return new RidgeEnd(
            X: 0.5 + Blend(-_FURTHEST_FROM_CENTRE, _FURTHEST_FROM_CENTRE, GetDraw(Draw.PointX, tileX, tileY)),
            Y: 0.5 + Blend(-_FURTHEST_FROM_CENTRE, _FURTHEST_FROM_CENTRE, GetDraw(Draw.PointY, tileX, tileY)),
            Height: Blend(3.4, 5.3, GetDraw(Draw.Height, tileX, tileY)),
            HalfWidth: Blend(0.17, 0.27, GetDraw(Draw.HalfWidth, tileX, tileY)));
    }

    /// <summary>
    /// A number from 0 to 1 that is always the same for one tile, direction and purpose.
    /// </summary>
    private double GetDraw(Draw draw, int tileX, int tileY, int direction = 0)
    {
        // Wrapped, so that a tile has one name whichever side of the map it is reached from.
        int x = LandscapeMath.Modulo(tileX, neighbourhood.Geometry.Width);
        int y = LandscapeMath.Modulo(tileY, neighbourhood.Geometry.Height);
        long drawSeed = unchecked((long)LandscapeMath.Hash(seed, _DRAW_LAYER, ((int)draw * _DIRECTIONS.Length) + direction));

        return LandscapeMath.Hash(drawSeed, x, y) / (double)ulong.MaxValue;
    }

    private bool IsHigh(int tileX, int tileY)
    {
        return !neighbourhood.IsOffTheMap(tileX, tileY)
            && neighbourhood.GetTile(tileX, tileY).EffectiveGeography is CampaignMapGeographyType.Hilly or CampaignMapGeographyType.Mountainous;
    }

    private bool IsHilly(int tileX, int tileY)
    {
        return !neighbourhood.IsOffTheMap(tileX, tileY) && neighbourhood.GetTile(tileX, tileY).EffectiveGeography == CampaignMapGeographyType.Hilly;
    }

    private static RidgeEnd Shift(RidgeEnd end, double x, double y)
    {
        return end with { X = end.X + x, Y = end.Y + y };
    }

    private static double Blend(double from, double to, double amount)
    {
        return from + (amount * (to - from));
    }
}
