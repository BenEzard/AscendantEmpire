using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.MapGeneration.Landscape;

/// <summary>
/// The campaign tiles a Battle Map is generated from: the tile itself and every tile within <see cref="TERRAIN_REACH"/> of it.
/// </summary>
/// <remarks>
/// Tiles are asked for by plain coordinates that may run off the map. On an axis that wraps they come round to the far side. On one that doesn't, terrain repeats the
/// nearest tile, and there are no rivers.
/// </remarks>
internal sealed class CampaignNeighbourhood
{
    /// <summary>
    /// How many tiles away terrain is shaped from: the tiles next to the Battle Map's own, the neighbours that decide where their ranges run, and one more, because the
    /// streams in the border are traced over the whole of the neighbouring tile.
    /// </summary>
    internal const int TERRAIN_REACH = 3;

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
    /// Every tile on the map within <paramref name="reach"/> of <paramref name="centre"/>, itself included. Generating its Battle Map takes <see cref="TERRAIN_REACH"/>.
    /// </summary>
    internal static IReadOnlyCollection<Coord> GetCoordsToLoad(Coord centre, CampaignMapGeometry geometry, int reach)
    {
        ArgumentNullException.ThrowIfNull(centre);
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentOutOfRangeException.ThrowIfNegative(reach);

        HashSet<Coord> coords = [];

        for (int y = centre.Y - reach; y <= centre.Y + reach; y++)
        {
            for (int x = centre.X - reach; x <= centre.X + reach; x++)
            {
                if (!IsOffTheMap(geometry, x, y))
                {
                    coords.Add(new Coord(LandscapeMath.Modulo(x, geometry.Width), LandscapeMath.Modulo(y, geometry.Height)));
                }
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

    internal bool IsOffTheMap(int tileX, int tileY)
    {
        return IsOffTheMap(Geometry, tileX, tileY);
    }

    private static bool IsOffTheMap(CampaignMapGeometry geometry, int tileX, int tileY)
    {
        return (!geometry.WrapsHorizontally && (tileX < 0 || tileX >= geometry.Width))
            || (!geometry.WrapsVertically && (tileY < 0 || tileY >= geometry.Height));
    }
}
