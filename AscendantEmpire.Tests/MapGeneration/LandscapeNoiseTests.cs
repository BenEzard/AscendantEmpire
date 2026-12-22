using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.MapGeneration.Landscape;

namespace AscendantEmpire.Tests.MapGeneration;

/// <summary>
/// Tests for the noise the landscape is shaped by, chiefly that it joins up across a wrapping map and does not repeat within a large one.
/// </summary>
[TestFixture]
internal class LandscapeNoiseTests
{
    private static LandscapeNoise Noise(long seed, int width, bool wraps)
    {
        return new LandscapeNoise(seed, new CampaignMapGeometry(CampaignMapOffsetId: 1, Width: width, Height: width, WrapsHorizontally: wraps, WrapsVertically: wraps));
    }

    private static double[] SampleRow(LandscapeNoise noise, int firstTileX)
    {
        return [.. Enumerable.Range(0, 50).Select(index => noise.Sample(new LandscapePosition(firstTileX + index, 3, 0.37, 0.61), featuresPerTile: 1))];
    }

    [Test, Description("Noise stays between -1 and 1, which is the range every height and threshold is worked out against.")]
    public void NoiseStaysInRange()
    {
        LandscapeNoise noise = Noise(seed: 11, width: 100, wraps: false);

        IEnumerable<double> samples = Enumerable.Range(0, 10_000)
            .Select(index => noise.Sample(new LandscapePosition(index % 100, index / 100, (index * 0.137) % 1, (index * 0.311) % 1), featuresPerTile: 3, octaves: 3));

        Assert.That(samples, Is.All.InRange(-1.0, 1.0));
    }

    [Test, Description("Noise carries on smoothly across the wrap, or the maps either side of a wrapping edge would not meet.")]
    public void NoiseRepeatsAcrossAWrap()
    {
        LandscapeNoise noise = Noise(seed: 11, width: 5, wraps: true);

        for (int row = 0; row < 20; row++)
        {
            double fractionY = (row + 0.5) / 20;
            double beyondTheEdge = noise.Sample(new LandscapePosition(-1, 2, 0.4, fractionY), featuresPerTile: 3, octaves: 3);
            double farSide = noise.Sample(new LandscapePosition(4, 2, 0.4, fractionY), featuresPerTile: 3, octaves: 3);
            double justBefore = noise.Sample(new LandscapePosition(4, 2, 0.999, fractionY), featuresPerTile: 3, octaves: 3);
            double justAfter = noise.Sample(new LandscapePosition(0, 2, 0.001, fractionY), featuresPerTile: 3, octaves: 3);

            Assert.That(beyondTheEdge, Is.EqualTo(farSide));
            Assert.That(justBefore, Is.EqualTo(justAfter).Within(0.2));
        }
    }

    [Test, Description("Noise does not start again after 256 tiles, so a very large map has no repeated battlefields.")]
    public void NoiseDoesNotRepeatWithinALargeMap()
    {
        LandscapeNoise noise = Noise(seed: 11, width: 600, wraps: false);

        Assert.That(SampleRow(noise, firstTileX: 256), Is.Not.EqualTo(SampleRow(noise, firstTileX: 0)));
    }

    [Test, Description("The whole 64-bit seed counts, so two seeds that differ only in their high bits give different land.")]
    public void SeedsDifferingOnlyInTheirHighBitsGiveDifferentNoise()
    {
        Assert.That(SampleRow(Noise(seed: 1L << 40, width: 100, wraps: false), 0), Is.Not.EqualTo(SampleRow(Noise(seed: 1L << 41, width: 100, wraps: false), 0)));
    }

    [Test, Description("Cells left of or above the map's origin belong to the tile before it, not to tile zero again.")]
    public void NegativeCellsFallInThePreviousTile()
    {
        LandscapePosition position = LandscapePosition.FromCell(cellX: -1, cellY: 14, inner: 14);

        Assert.That(position, Is.EqualTo(new LandscapePosition(-1, 1, 13.5 / 14, 0.5 / 14)));
    }
}
