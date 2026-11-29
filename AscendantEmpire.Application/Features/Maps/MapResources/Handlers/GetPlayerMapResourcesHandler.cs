using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.MapResources.GetPlayerMapResources;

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
/// The MapResources one Player has discovered, for drawing on the campaign map, with a quantity for the ones they can see right now.
/// </summary>
/// <remarks>
/// <para>
/// Three gates deciding different things. <b>Seen</b> decides whether the tile exists for this Player at all: ground they have never laid eyes on is drawn as
/// solid fog, and nothing on it may be disclosed. <b>Discovered</b> is stored, in <c>PlayerKnownMapResource</c>, and decides whether a resource on a seen tile
/// is reported: once a Player has found an instance it stays on their map wherever they go. <b>Observed</b> is derived live from their Observers' vision and
/// never stored, the same as sustenance and the support indicator, and decides only whether a quantity comes with it — a quantity moves as anyone extracts
/// from the tile, so giving one for an unwatched tile would leak what other Players have been doing there.
/// </para>
/// <para>
/// Being seen has to be asked separately because discovery does not imply it: <c>PlayerMapResourceDiscoveryService</c> seeds a row for every instance of a
/// default-discoverable type at setup, so without this gate a new Game would report every berry patch on the map to a Player who has not left their start
/// tile. See <see cref="ReadKnownAsync"/> for why it is not the explored stamp alone.
/// </para>
/// <para>
/// An unobserved entry is therefore the icon and nothing more. See "What a discovered MapResource shows" in
/// <c>docs/design/campaign-map/map-resources.md</c>.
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

        List<KnownInstance> known = await ReadKnownAsync(context, request, observedTileIds, cancelToken);

        // Only a watched Distribution has amounts to disclose, so the read is narrowed before it is made rather than filtered after.
        KnownInstance[] distributionsInSight = [.. known.Where(instance => instance.IsDistribution && observedTileIds.Contains(instance.CampaignMapId))];

        AssetAmountRead assetAmounts = await ReadAssetAmountsAsync(context, request, gameSeed, distributionsInSight, cancelToken);

        PlayerMapResourceEntry[] entries = [.. known
            .Select(instance => new
            {
                Instance = instance,
                Coord = geometry.GetCoord(instance.CampaignMapId),
                IsObserved = observedTileIds.Contains(instance.CampaignMapId)
            })
            .OrderBy(row => row.Coord.Y)
            .ThenBy(row => row.Coord.X)
            .ThenBy(row => row.Instance.Slot)
            .Select(row => new PlayerMapResourceEntry
            {
                X = row.Coord.X,
                Y = row.Coord.Y,
                Slot = row.Instance.Slot,
                MapResourceTypeId = row.Instance.MapResourceTypeId,
                IsObserved = row.IsObserved,
                EstimatedQuantity = row.IsObserved ? EstimateFor(gameSeed, request.PlayerId, row.Instance) : null,
                AssetAmounts = assetAmounts.ByInstance.TryGetValue(row.Instance.InstanceId, out List<PlayerMapResourceAssetAmount>? amounts) ? amounts : []
            })];

        // Built from the instances just read rather than from the catalogue, so the lookup holds exactly the types the entries name and cannot disclose one
        // the Player has discovered nothing of.
        PlayerMapResourceType[] types = [.. known
            .DistinctBy(instance => instance.MapResourceTypeId)
            .OrderBy(instance => instance.MapResourceTypeId)
            .Select(instance => new PlayerMapResourceType
            {
                Id = instance.MapResourceTypeId,
                Code = instance.Code,
                DisplayName = instance.DisplayName,
                IconPath = instance.IconPath
            })];

        return ServiceResult<PlayerMapResources>.Succeed(new PlayerMapResources
        {
            Resources = entries,
            Types = types,
            Assets = assetAmounts.Assets
        });
    }

    /// <summary>
    /// Every instance the Player has discovered on ground they have seen, with the type values a tile needs to draw it.
    /// </summary>
    /// <remarks>
    /// Not narrowed by whether a tile is watched <i>now</i>: a discovered MapResource stays on the Player's map wherever they are, and it is only its quantity
    /// that waits on an Observer. It <i>is</i> narrowed by whether they have ever seen the tile, which is a different question — a Player cannot be told what
    /// sits on ground they have never been to, and discovery is seeded map-wide at setup, so nothing else would stop a new Game disclosing the whole map's
    /// resources.
    /// <para>
    /// Seen means stamped as explored <b>or</b> in sight at this moment, which is how <c>GetPlayerCampaignMapHandler</c> decides the same thing. The two have
    /// to agree, and the stamp alone does not answer it: <c>FirstSeenOnTurnId</c> is written by the map read itself, so on a Player's first read of a new Game
    /// their start tiles are in plain sight with the stamp not yet written, and a berry patch beside their start position would be withheld from the tile
    /// drawing it.
    /// </para>
    /// <para>
    /// Query syntax for the joins: neither a discovery row nor an instance carries a navigation to what it names, so these are genuine joins between tables
    /// rather than projections through mapped relationships. The same join is written the same way in <c>MapResourceInstantiationService</c>. Exploration
    /// comes in as a subquery instead of a fourth join, so a Player's tile rows cannot multiply the instances they match.
    /// </para>
    /// </remarks>
    /// <param name="observedTileIds">The world-map tile ids the Player's Observers can see right now, which count as seen whatever the stamp says.</param>
    private static async Task<List<KnownInstance>> ReadKnownAsync(
        AscendantEmpireContext context,
        GetPlayerMapResourcesRequest request,
        IReadOnlyCollection<int> observedTileIds,
        CancellationToken cancelToken)
    {
        IQueryable<int> exploredTileIds = context.PlayerCampaignMaps
            .Where(playerTile => playerTile.GameId == request.GameId
                && playerTile.PlayerId == request.PlayerId
                && playerTile.FirstSeenOnTurnId != null)
            .Select(playerTile => playerTile.CampaignMapId);

        return await (
            from known in context.PlayerKnownMapResources.AsNoTracking()
            join instance in context.MapResourceInstances on known.MapResourceInstanceId equals instance.Id
            join type in context.MapResourceTypes on instance.MapResourceTypeId equals type.Id
            where known.GameId == request.GameId
                && known.PlayerId == request.PlayerId
                && (exploredTileIds.Contains(instance.CampaignMapId) || observedTileIds.Contains(instance.CampaignMapId))
            select new KnownInstance(
                instance.Id,
                instance.CampaignMapId,
                instance.Slot,
                instance.Quantity,
                instance.EstimationFuzzyFactor,
                type.Id,
                type.Code,
                type.DisplayName,
                type.IconPath,
                type.IsStratified,
                type.IsDistribution))
            .ToListAsync(cancelToken);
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
    /// Query syntax for the join, as in <see cref="ReadKnownAsync"/> and for the same reason: an amount carries no navigation to the Asset it names, so this
    /// is a genuine join between tables rather than a projection through a mapped relationship.
    /// </para>
    /// </remarks>
    /// <param name="distributionsInSight">The known Distribution instances on tiles the Player's Observers can see right now. Empty costs no query.</param>
    private static async Task<AssetAmountRead> ReadAssetAmountsAsync(
        AscendantEmpireContext context,
        GetPlayerMapResourcesRequest request,
        long gameSeed,
        IReadOnlyCollection<KnownInstance> distributionsInSight,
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
    /// One instance a Player has discovered, flattened with the type values the response's lookup needs.
    /// </summary>
    private sealed record KnownInstance(
        int InstanceId,
        int CampaignMapId,
        byte Slot,
        long? Quantity,
        decimal? EstimationFuzzyFactor,
        int MapResourceTypeId,
        string Code,
        string DisplayName,
        string? IconPath,
        bool IsStratified,
        bool IsDistribution);
}
