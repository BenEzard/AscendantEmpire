using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.BackendContracts.MapResources.GetPlayerMapResources;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Enums.Technologies;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Maps.MapResources.Handlers;

public record GetPlayerMapResourcesRequest(int GameId, int PlayerId) : IRequest<ServiceResult<PlayerMapResources>>;

internal class GetPlayerMapResourcesRequestValidator : Validator<GetPlayerMapResourcesRequest>
{
    public GetPlayerMapResourcesRequestValidator()
    {
        RuleFor(x => x.GameId)
            .GreaterThan(0).WithMessage("Game Id is required.");

        RuleFor(x => x.PlayerId)
            .GreaterThan(0).WithMessage("Player Id is required.");
    }
}

/// <summary>
/// The MapResources one Player's campaign map shows: live, with a quantity, on the tiles they watch, and as they last saw them everywhere else.
/// </summary>
/// <remarks>
/// <para>
/// On a tile in live sight the Player is told what they have discovered there, less anything exhausted, and their memory of the tile in
/// <see cref="PlayerSeenMapResource"/> is brought into line with it. This read is what refreshes that memory, as <c>GetPlayerTileAssetsHandler</c> does for piles.
/// </para>
/// <para>
/// Every other tile answers from memory alone, with no quantity. So a MapResource exhausted, regrown, spread or deleted out of sight changes nothing on the
/// Player's map until they look again, and leaks nothing of what other Players have been doing there.
/// </para>
/// <para>
/// See "What a discovered MapResource shows" in <c>docs/design/campaign-map/map-resources.md</c>.
/// </para>
/// <para>
/// Quantities are estimates, never the truth. See <see cref="MapResourceEstimationRules"/> and "Estimated quantity" in the same document.
/// </para>
/// </remarks>
internal class GetPlayerMapResourcesHandler(
    ILogger<GetPlayerMapResourcesHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    ISightDataReader sightDataReader,
    IFieldOfViewService fieldOfViewService
) : IRequestHandler<GetPlayerMapResourcesRequest, ServiceResult<PlayerMapResources>>
{
    public async Task<ServiceResult<PlayerMapResources>> Handle(GetPlayerMapResourcesRequest request, CancellationToken cancelToken)
    {
        var validator = new GetPlayerMapResourcesRequestValidator();
        ValidationResult validationResult = validator.Validate(request);

        if (validationResult.IsValid == false)
        {
            IEnumerable<string> errors = validationResult.Errors.Select(e => e.ErrorMessage);
            string error = $"Validation failed for {nameof(GetPlayerMapResourcesRequest)}.";
            logger.LogWarning("{Error} Errors: {Errors}", error, string.Join("; ", errors));

            return ServiceResult<PlayerMapResources>.Fail(errors.Prepend(error));
        }

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        CampaignMapGeometry? geometry = await sightDataReader.GetGeometryAsync(context, request.GameId, cancelToken);

        if (geometry is null)
        {
            string error = $"Game Id {request.GameId} was not found while reading the Player's MapResources.";
            logger.LogWarning("{Error}", error);

            return ServiceResult<PlayerMapResources>.NotFound(error);
        }

        ServiceResult<IReadOnlyCollection<ObserverFieldOfView>> fieldOfViewResult =
            await fieldOfViewService.GetPlayerFieldOfViewAsync(request.GameId, request.PlayerId, geometry, cancelToken);

        if (fieldOfViewResult.HasSucceeded == false)
        {
            const string error = "Error working out what a Player's Observers can see while reading their MapResources.";
            logger.LogWarning(error);

            return ServiceResult<PlayerMapResources>.Fail(fieldOfViewResult.Errors.Prepend(error));
        }

        // Several Observers can see one tile, and they all describe the same world-map tile, so the ids alone are what this read needs from them.
        HashSet<int> observedTileIds = [.. fieldOfViewResult.SuccessValue!.SelectMany(view => view.SeenTiles).Select(tile => tile.CampaignMapId)];

        long gameSeed = await context.GameIndex
            .Where(game => game.Id == request.GameId)
            .Select(game => game.GenerationSeed)
            .SingleAsync(cancelToken);

        MapResourceAvailability availability = await MapResourceAvailability.ReadAsync(context, request.GameId, request.PlayerId, cancelToken);
        int[] unavailableTypeIds = [.. availability.UnavailableTypeIds];

        List<KnownInstance> live = await ReadLiveAsync(context, request, observedTileIds, unavailableTypeIds, cancelToken);
        List<PlayerSeenMapResource> remembered = await ReadRememberedAsync(context, request, observedTileIds, unavailableTypeIds, cancelToken);

        await RefreshMemoryAsync(context, request, observedTileIds, live, cancelToken);

        KnownInstance[] distributionsInSight = [.. live.Where(instance => instance.IsDistribution)];

        AssetAmountRead assetAmounts = await ReadAssetAmountsAsync(context, request, gameSeed, distributionsInSight, [.. availability.ObsoleteAssetIds], cancelToken);

        PlayerMapResourceEntry[] entries = [.. live
            .Select(instance => ToEntry(
                geometry.GetCoord(instance.CampaignMapId),
                instance.Slot,
                instance.MapResourceTypeId,
                isObserved: true,
                EstimateFor(gameSeed, request.PlayerId, instance),
                assetAmounts.ByInstance.GetValueOrDefault(instance.InstanceId, [])))
            .Concat(remembered.Select(seen => ToEntry(
                geometry.GetCoord(seen.CampaignMapId),
                seen.Slot,
                seen.MapResourceTypeId,
                isObserved: false,
                estimatedQuantity: null,
                assetAmounts: [])))
            .OrderBy(entry => entry.Y)
            .ThenBy(entry => entry.X)
            .ThenBy(entry => entry.Slot)];

        // Only the types the entries name, so the lookup cannot disclose one the Player has discovered nothing of.
        int[] typeIds = [.. entries.Select(entry => entry.MapResourceTypeId).Distinct()];

        var typeRows = await context.MapResourceTypes
            .AsNoTracking()
            .Where(type => typeIds.Contains(type.Id))
            .OrderBy(type => type.Id)
            .Select(type => new { type.Id, type.Code, type.DisplayName, type.IconPath, type.RequiresResearchToExtract })
            .ToArrayAsync(cancelToken);

        int[] gatedTypeIds = [.. typeRows.Where(type => type.RequiresResearchToExtract).Select(type => type.Id)];

        Dictionary<int, string> requiredTechnologyNames = await ReadRequiredTechnologyNamesAsync(context, request, gatedTypeIds, cancelToken);

        PlayerMapResourceType[] types = [.. typeRows.Select(type => new PlayerMapResourceType
        {
            Id = type.Id,
            Code = type.Code,
            DisplayName = type.DisplayName,
            IconPath = type.IconPath,
            RequiredTechnologyName = requiredTechnologyNames.GetValueOrDefault(type.Id)
        })];

        return ServiceResult<PlayerMapResources>.Succeed(new PlayerMapResources
        {
            Resources = entries,
            Types = types,
            Assets = assetAmounts.Assets
        });
    }

    /// <summary>
    /// The technology each type the Player has yet to research is waiting for, by type id. Where several grant one, the lowest technology id.
    /// </summary>
    /// <param name="gatedTypeIds">The types that require research. Empty costs no query.</param>
    private static async Task<Dictionary<int, string>> ReadRequiredTechnologyNamesAsync(
        AscendantEmpireContext context,
        GetPlayerMapResourcesRequest request,
        int[] gatedTypeIds,
        CancellationToken cancelToken)
    {
        if (gatedTypeIds.Length == 0)
        {
            return [];
        }

        HashSet<int> researchedTypeIds = await MapResourceResearch.ReadResearchedTypeIdsAsync(context, request.GameId, request.PlayerId, cancelToken);
        int[] waitingTypeIds = [.. gatedTypeIds.Except(researchedTypeIds)];

        var grants = await context.TechnologyGrants
            .Where(grant => grant.TargetType == TechnologyGrantTargetType.MapResourceType && grant.GrantEffect == TechnologyGrantEffect.Unlock)
            .Where(grant => waitingTypeIds.Contains(grant.TargetId))
            .Select(grant => new { grant.TargetId, grant.TechnologyId, grant.Technology.DisplayName })
            .ToListAsync(cancelToken);

        return grants
            .GroupBy(grant => grant.TargetId)
            .ToDictionary(group => group.Key, group => group.MinBy(grant => grant.TechnologyId)!.DisplayName);
    }

    /// <summary>
    /// Every instance the Player has discovered on the tiles they are watching, less the exhausted ones and those of a type closed to them.
    /// </summary>
    /// <remarks>
    /// A Distribution is exhausted once every one of its Assets is at 0. A stratified instance never reads as exhausted, since its layers have to be surveyed.
    /// <para>
    /// Query syntax for the joins: neither a discovery row nor an instance carries a navigation to what it names, so these are genuine joins between tables
    /// rather than projections through mapped relationships. The same join is written the same way in <c>MapResourceInstantiationService</c>.
    /// </para>
    /// </remarks>
    private static async Task<List<KnownInstance>> ReadLiveAsync(
        AscendantEmpireContext context,
        GetPlayerMapResourcesRequest request,
        IReadOnlyCollection<int> observedTileIds,
        IReadOnlyCollection<int> unavailableTypeIds,
        CancellationToken cancelToken)
    {
        return await (
            from known in context.PlayerKnownMapResources.AsNoTracking()
            join instance in context.MapResourceInstances on known.MapResourceInstanceId equals instance.Id
            join type in context.MapResourceTypes on instance.MapResourceTypeId equals type.Id
            where known.GameId == request.GameId
                && known.PlayerId == request.PlayerId
                && observedTileIds.Contains(instance.CampaignMapId)
                && unavailableTypeIds.Contains(type.Id) == false
                && (instance.Quantity == null || instance.Quantity > 0)
                && (type.IsDistribution == false
                    || context.MapResourceInstanceAmounts.Any(amount => amount.MapResourceInstanceId == instance.Id && amount.Amount > 0))
            select new KnownInstance(
                instance.Id,
                instance.CampaignMapId,
                instance.Slot,
                instance.Quantity,
                instance.EstimationFuzzyFactor,
                type.Id,
                type.IsStratified,
                type.IsDistribution))
            .ToListAsync(cancelToken);
    }

    /// <summary>
    /// What the Player remembers on explored ground they are not watching.
    /// </summary>
    /// <remarks>
    /// Narrowed to explored ground because hiding a Player's map clears the explored stamp and leaves these rows, and fog must disclose nothing.
    /// </remarks>
    private static async Task<List<PlayerSeenMapResource>> ReadRememberedAsync(
        AscendantEmpireContext context,
        GetPlayerMapResourcesRequest request,
        IReadOnlyCollection<int> observedTileIds,
        IReadOnlyCollection<int> unavailableTypeIds,
        CancellationToken cancelToken)
    {
        IQueryable<int> exploredTileIds = context.PlayerCampaignMaps
            .Where(playerTile => playerTile.GameId == request.GameId
                && playerTile.PlayerId == request.PlayerId
                && playerTile.FirstSeenOnTurnId != null)
            .Select(playerTile => playerTile.CampaignMapId);

        return await context.PlayerSeenMapResources
            .AsNoTracking()
            .Where(seen => seen.GameId == request.GameId && seen.PlayerId == request.PlayerId)
            .Where(seen => unavailableTypeIds.Contains(seen.MapResourceTypeId) == false)
            .Where(seen => observedTileIds.Contains(seen.CampaignMapId) == false && exploredTileIds.Contains(seen.CampaignMapId))
            .ToListAsync(cancelToken);
    }

    /// <summary>
    /// Brings the Player's memory of every tile in sight into line with what is there now, forgetting whatever has gone.
    /// </summary>
    /// <remarks>
    /// Diffed rather than replaced, so a refetch that changes nothing writes nothing. A clash with another read of the same map is logged rather than failed:
    /// the answer does not depend on the write, and the next read of a tile in sight makes it good.
    /// </remarks>
    private async Task RefreshMemoryAsync(
        AscendantEmpireContext context,
        GetPlayerMapResourcesRequest request,
        IReadOnlyCollection<int> observedTileIds,
        IReadOnlyCollection<KnownInstance> live,
        CancellationToken cancelToken)
    {
        Dictionary<(int CampaignMapId, byte Slot), PlayerSeenMapResource> rememberedInSight = await context.PlayerSeenMapResources
            .Where(seen => seen.GameId == request.GameId && seen.PlayerId == request.PlayerId)
            .Where(seen => observedTileIds.Contains(seen.CampaignMapId))
            .ToDictionaryAsync(seen => (seen.CampaignMapId, seen.Slot), cancelToken);

        foreach (KnownInstance instance in live)
        {
            if (rememberedInSight.Remove((instance.CampaignMapId, instance.Slot), out PlayerSeenMapResource? seen))
            {
                seen.MapResourceTypeId = instance.MapResourceTypeId;

                continue;
            }

            context.PlayerSeenMapResources.Add(new PlayerSeenMapResource
            {
                GameId = request.GameId,
                PlayerId = request.PlayerId,
                CampaignMapId = instance.CampaignMapId,
                Slot = instance.Slot,
                MapResourceTypeId = instance.MapResourceTypeId
            });
        }

        // Whatever is left was remembered on a tile in sight and is no longer there.
        context.PlayerSeenMapResources.RemoveRange(rememberedInSight.Values);

        try
        {
            await context.SaveChangesAsync(cancelToken);
        }
        catch (DbUpdateException exception)
        {
            logger.LogWarning(exception, "Could not update Player Id {PlayerId}'s memory of the MapResources they can see in Game Id {GameId}.", request.PlayerId, request.GameId);
        }
    }

    private static PlayerMapResourceEntry ToEntry(
        Coord coord,
        byte slot,
        int mapResourceTypeId,
        bool isObserved,
        decimal? estimatedQuantity,
        IReadOnlyCollection<PlayerMapResourceAssetAmount> assetAmounts)
    {
        return new PlayerMapResourceEntry
        {
            X = coord.X,
            Y = coord.Y,
            Slot = slot,
            MapResourceTypeId = mapResourceTypeId,
            IsObserved = isObserved,
            EstimatedQuantity = estimatedQuantity,
            AssetAmounts = assetAmounts
        };
    }

    /// <summary>
    /// What a Distribution holds per Asset, for the instances the Player is watching, keyed on the instance, with the Assets those amounts name.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Only amounts above zero are read, so a wood felled out of a tile never reaches the client and nothing has to be inferred from a zero. An amount that
    /// survives may still be a fraction of a unit; whether so small a figure is worth drawing is the client's decision, not this read's.
    /// </para>
    /// <para>
    /// Every amount of one instance is estimated against the <b>instance's</b> key, never the Asset's, so all of them take the same multiplier and the shares
    /// the Player reads are the true shares even though the figures are not. Keying per Asset would let the proportions lie. See "Distribution" in
    /// <c>docs/design/campaign-map/map-resources.md</c>.
    /// </para>
    /// <para>
    /// Query syntax for the join, as in <see cref="ReadLiveAsync"/> and for the same reason: an amount carries no navigation to the Asset it names, so this
    /// is a genuine join between tables rather than a projection through a mapped relationship.
    /// </para>
    /// </remarks>
    /// <param name="distributionsInSight">The known Distribution instances on tiles the Player's Observers can see right now. Empty costs no query.</param>
    private static async Task<AssetAmountRead> ReadAssetAmountsAsync(
        AscendantEmpireContext context,
        GetPlayerMapResourcesRequest request,
        long gameSeed,
        IReadOnlyCollection<KnownInstance> distributionsInSight,
        int[] obsoleteAssetIds,
        CancellationToken cancelToken)
    {
        if (distributionsInSight.Count == 0)
        {
            return new AssetAmountRead([], []);
        }

        Dictionary<int, KnownInstance> instancesById = distributionsInSight.ToDictionary(instance => instance.InstanceId);

        // An array rather than the dictionary's key collection: the ids go into the query, and a plain array is what the provider translates to an IN list.
        int[] instanceIds = [.. instancesById.Keys];

        var rows = await (
            from amount in context.MapResourceInstanceAmounts.AsNoTracking()
            join asset in context.Assets on amount.AssetId equals asset.Id
            where amount.GameId == request.GameId
                && instanceIds.Contains(amount.MapResourceInstanceId)
                && obsoleteAssetIds.Contains(amount.AssetId) == false
                && amount.Amount > 0
            select new
            {
                amount.MapResourceInstanceId,
                amount.AssetId,
                amount.Amount,
                asset.DisplayName,
                asset.IconPath
            })
            .ToListAsync(cancelToken);

        var byInstance = new Dictionary<int, List<PlayerMapResourceAssetAmount>>();

        // One description per Asset however many tiles it grows on, so a forested map does not repeat a wood's name and icon per tile. Only the Assets that
        // survive estimation go in, so the lookup never describes a wood no amount names.
        var assetsById = new Dictionary<int, PlayerMapResourceAsset>();

        foreach (var row in rows)
        {
            KnownInstance instance = instancesById[row.MapResourceInstanceId];

            long? estimate = MapResourceEstimationRules.Estimate(
                gameSeed,
                instance.InstanceId,
                request.PlayerId,
                row.Amount,
                instance.EstimationFuzzyFactor);

            if (estimate == null)
            {
                continue;
            }

            if (byInstance.TryGetValue(row.MapResourceInstanceId, out List<PlayerMapResourceAssetAmount>? amounts) == false)
            {
                amounts = [];
                byInstance[row.MapResourceInstanceId] = amounts;
            }

            amounts.Add(new PlayerMapResourceAssetAmount
            {
                AssetId = row.AssetId,
                EstimatedAmount = ScaledAmount.FromRaw(estimate.Value).ToDecimal()
            });

            assetsById[row.AssetId] = new PlayerMapResourceAsset
            {
                Id = row.AssetId,
                DisplayName = row.DisplayName,
                IconPath = row.IconPath
            };
        }

        // Largest first, so the wood that dominates the tile is read first. Ordered after the estimate rather than in the query, which comes to the same
        // ranking — one multiplier across the instance preserves it — but says so where the multiplier is applied.
        foreach (List<PlayerMapResourceAssetAmount> amounts in byInstance.Values)
        {
            amounts.Sort((first, second) => second.EstimatedAmount.CompareTo(first.EstimatedAmount));
        }

        PlayerMapResourceAsset[] assets = [.. assetsById.Values.OrderBy(asset => asset.Id)];

        return new AssetAmountRead(byInstance, assets);
    }

    /// <summary>
    /// What the Player is shown for the instance, in whole units, or <see langword="null"/> where it holds no single quantity to estimate.
    /// </summary>
    /// <remarks>
    /// A stratified instance's quantity is in layers the Player has to survey, so it is reported without a number until the work that presents those lands. A
    /// Distribution has no single quantity at all: its amounts are per Asset, in <c>PlayerMapResourceEntry.AssetAmounts</c>, and no total is stored.
    /// <para>
    /// Descaled before it leaves, as sustenance amounts are, so the estimate reaches the client in the units a Player reads rather than in raw scaled ones.
    /// </para>
    /// </remarks>
    private static decimal? EstimateFor(long gameSeed, int playerId, KnownInstance instance)
    {
        if (instance.IsStratified || instance.IsDistribution || instance.Quantity == null)
        {
            return null;
        }

        long? estimate = MapResourceEstimationRules.Estimate(
            gameSeed,
            instance.InstanceId,
            playerId,
            instance.Quantity.Value,
            instance.EstimationFuzzyFactor);

        return estimate == null ? null : ScaledAmount.FromRaw(estimate.Value).ToDecimal();
    }

    /// <summary>
    /// What one pass over a Player's watched Distributions yields: the amounts, keyed on the instance that holds them, and the Assets those amounts name.
    /// </summary>
    /// <remarks>
    /// The two come back together because they are built from the same rows. Splitting the read would either query twice or hand the caller the raw rows to
    /// group itself.
    /// </remarks>
    private sealed record AssetAmountRead(
        Dictionary<int, List<PlayerMapResourceAssetAmount>> ByInstance,
        IReadOnlyCollection<PlayerMapResourceAsset> Assets);

    /// <summary>
    /// One discovered instance on a tile in sight, flattened with the type flags that say where its quantity lives.
    /// </summary>
    private sealed record KnownInstance(
        int InstanceId,
        int CampaignMapId,
        byte Slot,
        long? Quantity,
        decimal? EstimationFuzzyFactor,
        int MapResourceTypeId,
        bool IsStratified,
        bool IsDistribution);
}
