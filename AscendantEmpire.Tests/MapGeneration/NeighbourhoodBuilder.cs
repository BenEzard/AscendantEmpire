using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.MapGeneration.Landscape;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Tests.MapGeneration;

/// <summary>
/// Builds small campaign maps for the landscape tests, and hands out the block around any tile of one.
/// </summary>
internal sealed class NeighbourhoodBuilder
{
    private readonly CampaignMapGeometry _geometry;
    private readonly Dictionary<Coord, CampaignLandscapeTile> _tiles = [];

    internal NeighbourhoodBuilder(int width, int height, bool wraps)
    {
        _geometry = new CampaignMapGeometry(CampaignMapOffsetId: 1, Width: width, Height: height, WrapsHorizontally: wraps, WrapsVertically: wraps);

        Fill(BiomeType.Grassland, CampaignMapGeographyType.Flat);
    }

    /// <summary>
    /// Gives every tile the same terrain, and clears any rivers.
    /// </summary>
    internal NeighbourhoodBuilder Fill(BiomeType biome, CampaignMapGeographyType geography)
    {
        for (int y = 0; y < _geometry.Height; y++)
        {
            for (int x = 0; x < _geometry.Width; x++)
            {
                _tiles[new Coord(x, y)] = new CampaignLandscapeTile(biome, geography, RiverWidth.None, RiverWidth.None);
            }
        }

        return this;
    }

    internal NeighbourhoodBuilder Set(int x, int y, BiomeType biome, CampaignMapGeographyType geography)
    {
        Coord coord = new(x, y);
        _tiles[coord] = _tiles[coord] with { Biome = biome, Geography = geography };

        return this;
    }

    internal NeighbourhoodBuilder River(int x, int y, RiverEdgeSide side, RiverWidth width)
    {
        Coord coord = new(x, y);
        _tiles[coord] = side == RiverEdgeSide.South ? _tiles[coord] with { SouthRiver = width } : _tiles[coord] with { EastRiver = width };

        return this;
    }

    /// <summary>
    /// The block around one tile, holding only the tiles a real caller would have loaded.
    /// </summary>
    internal CampaignNeighbourhood Build(int centreX, int centreY)
    {
        Coord centre = new(centreX, centreY);
        Dictionary<Coord, CampaignLandscapeTile> block = CampaignNeighbourhood.GetCoordsToLoad(centre, _geometry, CampaignNeighbourhood.TERRAIN_REACH)
            .ToDictionary(coord => coord, coord => _tiles[coord]);

        return new CampaignNeighbourhood(centre, _geometry, block);
    }
}
