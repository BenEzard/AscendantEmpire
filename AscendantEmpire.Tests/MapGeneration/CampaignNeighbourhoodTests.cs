using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.MapGeneration.Landscape;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Tests.MapGeneration;

/// <summary>
/// Tests for the block of campaign tiles a Battle Map is generated from: which tiles it needs, and what it reads beyond the map's edge.
/// </summary>
[TestFixture]
internal class CampaignNeighbourhoodTests
{
    private const int _WIDTH = 5;
    private const int _HEIGHT = 4;

    private static CampaignMapGeometry Geometry(bool wraps)
    {
        return new CampaignMapGeometry(CampaignMapOffsetId: 1, Width: _WIDTH, Height: _HEIGHT, WrapsHorizontally: wraps, WrapsVertically: wraps);
    }

    [Test, Description("A tile away from the edge needs itself and every neighbour, diagonals included, because terrain blends into all of them.")]
    public void InteriorTileLoadsTheWholeBlock()
    {
        IEnumerable<Coord> expected = Enumerable.Range(1, 3).SelectMany(y => Enumerable.Range(1, 3).Select(x => new Coord(x, y)));

        Assert.That(CampaignNeighbourhood.GetCoordsToLoad(new Coord(2, 2), Geometry(wraps: false), reach: 1), Is.EquivalentTo(expected));
    }

    [TestCase(3, 3, false, 49, Description = "Streams in the border are traced over the whole neighbouring tile, whose ranges depend on its neighbours, so terrain needs every tile up to three away.")]
    [TestCase(0, 0, false, 16, Description = "Three away from a corner that does not wrap, only the tiles on the map are asked for.")]
    [TestCase(0, 0, true, 49, Description = "Three away from a corner that wraps, the block is whole again, reaching round to the far side.")]
    public void TerrainLoadsTilesThreeAway(int x, int y, bool wraps, int expected)
    {
        CampaignMapGeometry geometry = new(CampaignMapOffsetId: 1, Width: 7, Height: 7, WrapsHorizontally: wraps, WrapsVertically: wraps);
        IReadOnlyCollection<Coord> coords = CampaignNeighbourhood.GetCoordsToLoad(new Coord(x, y), geometry, CampaignNeighbourhood.TERRAIN_REACH);

        Assert.That(coords, Has.Count.EqualTo(expected));
        Assert.That(coords.Contains(new Coord(5, 5)), Is.EqualTo(x == 3 || wraps));
    }

    [Test, Description("A corner of a map that does not wrap asks only for tiles that exist, so the load cannot come back short.")]
    public void CornerOfANonWrappingMapLoadsOnlyTilesOnTheMap()
    {
        Coord[] expected = [new(0, 0), new(1, 0), new(0, 1), new(1, 1)];

        Assert.That(CampaignNeighbourhood.GetCoordsToLoad(new Coord(0, 0), Geometry(wraps: false), reach: 1), Is.EquivalentTo(expected));
    }

    [Test, Description("A corner of a wrapping map reaches round to the far side, which is where its neighbours really are.")]
    public void CornerOfAWrappingMapLoadsTheFarSide()
    {
        IReadOnlyCollection<Coord> coords = CampaignNeighbourhood.GetCoordsToLoad(new Coord(0, 0), Geometry(wraps: true), reach: 1);

        Assert.That(coords, Has.Count.EqualTo(9));
        Assert.That(coords, Is.SupersetOf(new Coord[] { new(4, 3), new(4, 0), new(0, 3) }));
    }

    [Test, Description("Terrain beyond the edge of the map repeats the nearest real tile, so an edge map has something to blend into.")]
    public void OffTheMapReadsTheNearestTile()
    {
        CampaignNeighbourhood neighbourhood = new NeighbourhoodBuilder(_WIDTH, _HEIGHT, wraps: false)
            .Set(0, 2, BiomeType.Desert, CampaignMapGeographyType.Hilly)
            .Build(0, 2);

        Assert.That(neighbourhood.GetTile(-1, 2), Is.EqualTo(neighbourhood.GetTile(0, 2)));
        Assert.That(neighbourhood.GetTile(-1, 2).Biome, Is.EqualTo(BiomeType.Desert));
    }

    [Test, Description("Rivers are not repeated beyond the edge of the map, or a river one tile in would appear a second time along the edge itself.")]
    public void OffTheMapHasNoRiver()
    {
        CampaignNeighbourhood neighbourhood = new NeighbourhoodBuilder(_WIDTH, _HEIGHT, wraps: false)
            .River(0, 2, RiverEdgeSide.East, RiverWidth.Large)
            .Build(0, 2);

        Assert.That(neighbourhood.GetEastRiver(0, 2), Is.EqualTo(RiverWidth.Large));
        Assert.That(neighbourhood.GetEastRiver(-1, 2), Is.EqualTo(RiverWidth.None));
    }

    [Test, Description("On a wrapping map the river on the first column's west side belongs to the last column, and is found there.")]
    public void WrappedRiverIsReadFromTheFarSide()
    {
        CampaignNeighbourhood neighbourhood = new NeighbourhoodBuilder(_WIDTH, _HEIGHT, wraps: true)
            .River(4, 2, RiverEdgeSide.East, RiverWidth.Medium)
            .Build(0, 2);

        Assert.That(neighbourhood.GetEastRiver(-1, 2), Is.EqualTo(RiverWidth.Medium));
    }

    [Test, Description("A tile the caller failed to load is an error naming the tile, never silently treated as some default terrain.")]
    public void MissingTileIsAnError()
    {
        CampaignNeighbourhood neighbourhood = new(new Coord(2, 2), Geometry(wraps: false), new Dictionary<Coord, CampaignLandscapeTile>());

        Assert.That(() => neighbourhood.GetTile(2, 2), Throws.InvalidOperationException.With.Message.Contains("(2, 2)"));
    }
}
