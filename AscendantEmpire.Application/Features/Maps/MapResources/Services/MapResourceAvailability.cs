using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Domain.Entities.Turns;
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

    private MapResourceAvailability(IReadOnlySet<int> unavailableTypeIds, IReadOnlySet<int> obsoleteAssetIds, IReadOnlySet<(int TypeId, int LayerNumber)> lockedLayers)
    {
        UnavailableTypeIds = unavailableTypeIds;
        ObsoleteAssetIds = obsoleteAssetIds;
        _lockedLayers = lockedLayers;
    }

    /// <summary>
    /// The types the Player must be given no sign of, because they are locked or their every Asset is obsolete.
    /// </summary>
    public IReadOnlySet<int> UnavailableTypeIds { get; }

    /// <summary>
    /// The Assets that are obsolete for the Player, to be left out of whatever an available type shows or gives.
    /// </summary>
    public IReadOnlySet<int> ObsoleteAssetIds { get; }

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

        HashSet<int> unavailableTypeIds = Resolve(
            lockedTypeIds,
            switches.Where(row => row.Kind == MapResourceSwitchKind.Discovery).Select(row => (row.MapResourceTypeId, row.IsEnabled)));

        HashSet<int> obsoleteAssetIds = await ReadObsoleteAssetIdsAsync(context, gameId, playerId, cancelToken);
        unavailableTypeIds.UnionWith(await ReadObsoleteTypeIdsAsync(context, obsoleteAssetIds, cancelToken));

        return new MapResourceAvailability(
            unavailableTypeIds,
            obsoleteAssetIds,
            Resolve(
                lockedLayers.Select(layer => (layer.MapResourceTypeId, layer.LayerNumber)),
                switches
                    .Where(row => row.Kind == MapResourceSwitchKind.SurveyLayer && row.LayerNumber != null)
                    .Select(row => ((row.MapResourceTypeId, row.LayerNumber!.Value), row.IsEnabled))));
    }

    private static async Task<HashSet<int>> ReadObsoleteAssetIdsAsync(AscendantEmpireContext context, int gameId, int playerId, CancellationToken cancelToken)
    {
        IQueryable<TurnQueue> activeQueue = CampaignTurnQueueQuery.Active(context, gameId);

        return await context.PlayerUnlockedAssets
            .Where(unlock => unlock.PlayerId == playerId)
            .Where(unlock => activeQueue.Any(queue => unlock.ObsoleteOnRound <= queue.CurrentRoundNumber))
            .Select(unlock => unlock.AssetId)
            .ToHashSetAsync(cancelToken);
    }

    /// <summary>
    /// The types whose every Asset is obsolete, wherever the type keeps its Assets. A type with no Assets is not one of them.
    /// </summary>
    private static async Task<IEnumerable<int>> ReadObsoleteTypeIdsAsync(AscendantEmpireContext context, HashSet<int> obsoleteAssetIds, CancellationToken cancelToken)
    {
        if (obsoleteAssetIds.Count == 0)
        {
            return [];
        }

        var typeAssets = await context.MapResourceTypeYields
            .Select(yield => new { yield.MapResourceTypeId, yield.AssetId })
            .Union(context.MapResourceDistributionScenarioAmounts.Select(amount => new { amount.Scenario.MapResourceTypeId, amount.AssetId }))
            .Union(context.MapResourceTypeLayers.Select(layer => new { layer.MapResourceTypeId, layer.AssetId }))
            .ToListAsync(cancelToken);

        return typeAssets
            .GroupBy(typeAsset => typeAsset.MapResourceTypeId)
            .Where(group => group.All(typeAsset => obsoleteAssetIds.Contains(typeAsset.AssetId)))
            .Select(group => group.Key);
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
