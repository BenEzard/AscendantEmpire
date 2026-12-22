using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;

namespace AscendantEmpire.Application.MapGeneration.Landscape;

/// <summary>
/// Smooth gradient noise laid over the whole campaign map, joining up with itself wherever the map wraps.
/// </summary>
/// <remarks>
/// Not built on <c>PerlinNoise</c>, whose table repeats every 256 cells whatever the size of the map, so it can neither join at an arbitrary width nor stay varied across a
/// large one. Here each gradient is hashed straight from the seed and its position.
/// </remarks>
internal sealed class LandscapeNoise(long seed, CampaignMapGeometry geometry)
{
    private const int _GRADIENT_COUNT = 32;

    // Unit gradients peak at the square root of a half, so this brings the range out to -1 to 1.
    private static readonly double _RANGE_SCALE = Math.Sqrt(2);

    private static readonly (double X, double Y)[] _GRADIENTS =
        [.. Enumerable.Range(0, _GRADIENT_COUNT).Select(index => Math.SinCos(Math.Tau * index / _GRADIENT_COUNT)).Select(angle => (angle.Cos, angle.Sin))];

    /// <summary>
    /// The noise for one purpose. Each layer number gives noise unrelated to the others, and must not be used twice.
    /// </summary>
    internal static LandscapeNoise ForLayer(long seed, int layer, CampaignMapGeometry geometry)
    {
        return new LandscapeNoise(unchecked((long)LandscapeMath.Hash(seed, layer, 0)), geometry);
    }

    /// <summary>
    /// The noise at a point, between -1 and 1.
    /// </summary>
    /// <param name="position">Where to sample. The tile may lie off the map.</param>
    /// <param name="featuresPerTile">How many bumps fit across one campaign tile.</param>
    /// <param name="octaves">How many layers of finer detail to add, each twice as fine and half as strong as the last.</param>
    internal double Sample(LandscapePosition position, int featuresPerTile, int octaves = 1)
    {
        double total = 0;
        double amplitude = 1;
        double totalAmplitude = 0;
        int frequency = featuresPerTile;

        for (int octave = 0; octave < octaves; octave++)
        {
            total += amplitude * SampleLayer(position, frequency, octave);
            totalAmplitude += amplitude;
            amplitude /= 2;
            frequency *= 2;
        }

        return Math.Clamp(total / totalAmplitude, -1, 1);
    }

    private double SampleLayer(LandscapePosition position, int frequency, int octave)
    {
        double scaledX = position.FractionX * frequency;
        double scaledY = position.FractionY * frequency;
        int stepX = (int)Math.Floor(scaledX);
        int stepY = (int)Math.Floor(scaledY);
        int latticeX = (position.TileX * frequency) + stepX;
        int latticeY = (position.TileY * frequency) + stepY;
        double offsetX = scaledX - stepX;
        double offsetY = scaledY - stepY;

        double top = Lerp(Slope(0, 0), Slope(1, 0), Fade(offsetX));
        double bottom = Lerp(Slope(0, 1), Slope(1, 1), Fade(offsetX));

        return Lerp(top, bottom, Fade(offsetY)) * _RANGE_SCALE;

        double Slope(int cornerX, int cornerY)
        {
            int x = geometry.WrapsHorizontally ? LandscapeMath.Modulo(latticeX + cornerX, geometry.Width * frequency) : latticeX + cornerX;
            int y = geometry.WrapsVertically ? LandscapeMath.Modulo(latticeY + cornerY, geometry.Height * frequency) : latticeY + cornerY;
            (double gradientX, double gradientY) = _GRADIENTS[LandscapeMath.Hash(seed + octave, x, y) % _GRADIENT_COUNT];

            return (gradientX * (offsetX - cornerX)) + (gradientY * (offsetY - cornerY));
        }
    }

    private static double Fade(double value)
    {
        return value * value * value * ((value * ((value * 6) - 15)) + 10);
    }

    private static double Lerp(double from, double to, double amount)
    {
        return from + (amount * (to - from));
    }
}
