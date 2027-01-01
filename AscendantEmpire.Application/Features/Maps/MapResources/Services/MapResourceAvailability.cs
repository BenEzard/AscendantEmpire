using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Enums.MapResources;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Maps.MapResources.Services;

/// <summary>
/// Which MapResourceTypes, and which of their layers, are closed to one Player.
/// </summary>
/// <remarks>
/// Shared by everything that discovers, shows, harvests, takes or feeds from a patch, so a type can never be open in one and closed in another. Disagreeing
/// switches are resolved as <c>PlayerMapResourceSwitch</c> describes.
/// </remarks>
internal sealed class MapResourceAvailability
{
    private readonly IReadOnlySet<(int TypeId, int LayerNumber)> _lockedLayers;

    private MapResourceAvailability(IReadOnlySet<int> unavailableTypeIds, IReadOnlySet<(int TypeId, int LayerNumber)> lockedLayers)
    {
        UnavailableTypeIds = unavailableTypeIds;
        _lockedLayers = lockedLayers;
    }

    /// <summary>
    /// The types the Player must be given no sign of.
    /// </summary>
    public IReadOnlySet<int> UnavailableTypeIds { get; }

    /// <summary>
    /// Whether a layer's own lock is closed to the Player, whatever its type's lock says.
    /// </summary>
    public bool IsLayerLocked(int typeId, int layerNumber)
    {
        return _lockedLayers.Contains((typeId, layerNumber));
    }

    public static async Task<MapResourceAvailability> ReadAsync(AscendantEmpireContext context, int gameId, int playerId, CancellationToken cancelToken)
    {
        var switches = await context.PlayerMapResourceSwitches
            .Where(playerSwitch => playerSwitch.GameId == gameId && playerSwitch.PlayerId == playerId)
            .Where(playerSwitch => playerSwitch.Kind == MapResourceSwitchKind.Discovery || playerSwitch.Kind == MapResourceSwitchKind.SurveyLayer)
            .Select(playerSwitch => new { playerSwitch.Kind, playerSwitch.MapResourceTypeId, playerSwitch.LayerNumber, playerSwitch.IsEnabled })
            .ToListAsync(cancelToken);

        List<int> lockedTypeIds = await context.MapResourceTypes
            .Where(type => type.IsLockedUntilTechnology)
            .Select(type => type.Id)
            .ToListAsync(cancelToken);

        var lockedLayers = await context.MapResourceTypeLayers
            .Where(layer => layer.IsLockedUntilTechnology)
            .Select(layer => new { layer.MapResourceTypeId, layer.LayerNumber })
            .ToListAsync(cancelToken);

        return new MapResourceAvailability(
            Resolve(
                lockedTypeIds,
                switches.Where(row => row.Kind == MapResourceSwitchKind.Discovery).Select(row => (row.MapResourceTypeId, row.IsEnabled))),
            Resolve(
                lockedLayers.Select(layer => (layer.MapResourceTypeId, layer.LayerNumber)),
                switches
                    .Where(row => row.Kind == MapResourceSwitchKind.SurveyLayer && row.LayerNumber != null)
                    .Select(row => ((row.MapResourceTypeId, row.LayerNumber!.Value), row.IsEnabled))));
    }

    /// <summary>
    /// The keys that end up closed: those locked by default, less any switched on, plus any switched off.
    /// </summary>
    private static HashSet<TKey> Resolve<TKey>(IEnumerable<TKey> lockedByDefault, IEnumerable<(TKey Key, bool IsEnabled)> switches)
    {
        ILookup<bool, TKey> keysByState = switches.ToLookup(entry => entry.IsEnabled, entry => entry.Key);

        return [.. lockedByDefault.Except(keysByState[true]).Union(keysByState[false])];
    }
}
