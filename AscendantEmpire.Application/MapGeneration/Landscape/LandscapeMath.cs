namespace AscendantEmpire.Application.MapGeneration.Landscape;

/// <summary>
/// The arithmetic the landscape is addressed, seeded and blended with.
/// </summary>
internal static class LandscapeMath
{
    /// <summary>
    /// Division that rounds down, so the cell left of the map's origin belongs to tile -1 rather than tile 0.
    /// </summary>
    internal static int FloorDivide(int value, int divisor)
    {
        return (value - Modulo(value, divisor)) / divisor;
    }

    /// <summary>
    /// The remainder of <see cref="FloorDivide"/>, which is never negative.
    /// </summary>
    internal static int Modulo(int value, int divisor)
    {
        int remainder = value % divisor;

        return remainder < 0 ? remainder + divisor : remainder;
    }

    /// <summary>
    /// Scrambles a seed and a position into a well-spread 64-bit value, using every bit of the seed.
    /// </summary>
    internal static ulong Hash(long seed, int first, int second)
    {
        ulong position = ((ulong)(uint)first << 32) | (uint)second;

        return Mix(Mix(unchecked((ulong)seed)) ^ position);
    }

    /// <summary>
    /// Eases a value from 0 to 1 so that it starts and stops gently. Anything outside that range is held at the nearer end.
    /// </summary>
    internal static double Ease(double value)
    {
        double held = Math.Clamp(value, 0, 1);

        return held * held * (3 - (2 * held));
    }

    // The SplitMix64 finaliser.
    private static ulong Mix(ulong value)
    {
        unchecked
        {
            value += 0x9E3779B97F4A7C15UL;
            value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
            value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;

            return value ^ (value >> 31);
        }
    }
}
