using AscendantEmpire.Application.Features.ForceOrders.Movement;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.MapGeneration.Landscape;

/// <summary>
/// The campaign tiles a Battle Map is generated from: the tile itself and every tile around it.
/// </summary>
/// <remarks>
/// Tiles are asked for by plain coordinates that may run off the map. On an axis that wraps they come round to the far side. On one that doesn't, terrain repeats the
/// nearest tile, and there are no rivers.
/// </remarks>
internal sealed class CampaignNeighbourhood
{
    private readonly IReadOnlyDictionary<Coord, CampaignLandscapeTile> _tilesByCoord;

    internal CampaignNeighbourhood(Coord centre, CampaignMapGeometry geometry, IReadOnlyDictionary<Coord, CampaignLandscapeTile> tilesByCoord)
    {
        ArgumentNullException.ThrowIfNull(centre);
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(tilesByCoord);

        Centre = centre;
        Geometry = geometry;
        _tilesByCoord = tilesByCoord;
    }

    internal Coord Centre { get; }

    internal CampaignMapGeometry Geometry { get; }

    /// <summary>
    /// Which tiles have to be loaded to generate the Battle Map of <paramref name="centre"/>.
    /// </summary>
    internal static IReadOnlyCollection<Coord> GetCoordsToLoad(Coord centre, CampaignMapGeometry geometry)
    {
        ArgumentNullException.ThrowIfNull(centre);
        ArgumentNullException.ThrowIfNull(geometry);

        HashSet<Coord> coords = [centre];

        foreach (MoveDirection direction in Enum.GetValues<MoveDirection>())
        {
            if (MapDirections.TryGetNeighbour(centre, direction, geometry.Width, geometry.Height, geometry.WrapsHorizontally, geometry.WrapsVertically, out Coord? neighbour))
            {
                coords.Add(neighbour!);
            }
        }

        return coords;
    }

    internal CampaignLandscapeTile GetTile(int tileX, int tileY)
    {
        int x = Geometry.WrapsHorizontally ? LandscapeMath.Modulo(tileX, Geometry.Width) : Math.Clamp(tileX, 0, Geometry.Width - 1);
        int y = Geometry.WrapsVertically ? LandscapeMath.Modulo(tileY, Geometry.Height) : Math.Clamp(tileY, 0, Geometry.Height - 1);

        Coord coord = new(x, y);

        if (!_tilesByCoord.TryGetValue(coord, out CampaignLandscapeTile tile))
        {
            throw new InvalidOperationException($"Campaign tile {coord} is needed to generate the Battle Map of {Centre}, but was not loaded.");
        }

        return tile;
    }

    internal RiverWidth GetSouthRiver(int tileX, int tileY)
    {
        return IsOffTheMap(tileX, tileY) ? RiverWidth.None : GetTile(tileX, tileY).SouthRiver;
    }

    internal RiverWidth GetEastRiver(int tileX, int tileY)
    {
        return IsOffTheMap(tileX, tileY) ? RiverWidth.None : GetTile(tileX, tileY).EastRiver;
    }

    private bool IsOffTheMap(int tileX, int tileY)
    {
        return (!Geometry.WrapsHorizontally && (tileX < 0 || tileX >= Geometry.Width))
            || (!Geometry.WrapsVertically && (tileY < 0 || tileY >= Geometry.Height));
    }
}
