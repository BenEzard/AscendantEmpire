using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Classes;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.ForceOrders.ContextActions;
using AscendantEmpire.Application.Features.ForceOrders.ContextActions.Strategies;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.Features.Maps.TileAssets.Classes;
using AscendantEmpire.Application.Features.Maps.TileAssets.Services;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.ForceOrders.TakeResources;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Forces;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.ForceOrders.Handlers;

/// <summary>
/// A request to redistribute what the Forces on a tile are carrying: off the piles and MapResources under their feet, between each other, or out of their holds.
/// </summary>
/// <remarks>
/// <para>
/// Deliberately not a <c>ForceOrder</c>. A context action resolves now; a <c>ForceOrder</c> is a standing order the turn processor advances. Taking costs
/// the Force its whole turn without ever becoming one, exactly as a split does.
/// </para>
/// <para>
/// <b>The plan is a destination, not a list of movements.</b> Each Force says what it should finish holding, and the handler works out the rest: a Force
/// holding less than it did funds the Forces holding more, whatever is still wanted comes off the tile, and whatever is left over is dropped there.
/// </para>
/// <para>
/// <b>The drop is derived, never sent.</b> A hold can carry a fraction of a unit that the dialog shows rounded down, so a client-sent drop could never match
/// what is actually left over. See <see cref="ITileAssetDropService"/> for where it goes.
/// </para>
/// </remarks>
public record TakeResourcesRequest(
    int GameId,
    int PlayerId,
    IReadOnlyCollection<TakeResourcesPlannedForce> Forces
) : IRequest<ServiceResult<TakeResourcesResult>>;

/// <summary>What one Force should be carrying once the order is done.</summary>
public record TakeResourcesPlannedForce(int UnitInstanceId, IReadOnlyCollection<TakeResourcesPlannedAsset> Carrying);

/// <summary>One Asset in a Force's plan, in whole units.</summary>
public record TakeResourcesPlannedAsset(int AssetId, int Quantity);

internal class TakeResourcesRequestValidator : Validator<TakeResourcesRequest>
{
    public TakeResourcesRequestValidator()
    {
        RuleFor(x => x.GameId)
            .GreaterThan(0).WithMessage("Game Id is required.");

        RuleFor(x => x.PlayerId)
            .GreaterThan(0).WithMessage("Player Id is required.");

        RuleFor(x => x.Forces)
            .NotEmpty().WithMessage("At least one Force is required.");

        RuleForEach(x => x.Forces)
            .Must(plan => plan.UnitInstanceId > 0).WithMessage("Every force in the plan needs a Unit Instance Id.")
            .Must(plan => plan.Carrying.All(line => line.AssetId > 0)).WithMessage("Every line in a force's plan needs an Asset Id.")
            .Must(plan => plan.Carrying.All(line => line.Quantity >= 0)).WithMessage("A planned quantity cannot be negative.");
    }
}

internal class TakeResourcesHandler(
    ILogger<TakeResourcesHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    IOwnCampaignTurnService ownCampaignTurnService,
    IForceContextActionService contextActionService,
    ITakeableMapResourceReader takeableMapResourceReader,
    IAssetBankProvisioningService assetBankProvisioningService,
    IAssetBankCargoService assetBankCargoService,
    IForceCarryingCapacityReader forceCarryingCapacityReader,
    ITileAssetReader tileAssetReader,
    ITileAssetDropService tileAssetDropService
) : IRequestHandler<TakeResourcesRequest, ServiceResult<TakeResourcesResult>>
{
    public async Task<ServiceResult<TakeResourcesResult>> Handle(TakeResourcesRequest request, CancellationToken cancelToken)
    {
        var validator = new TakeResourcesRequestValidator();
        ValidationResult validationResult = validator.Validate(request);

        if (!validationResult.IsValid)
        {
            IEnumerable<string> errors = validationResult.Errors.Select(e => e.ErrorMessage);
            string error = $"Validation failed for {nameof(TakeResourcesRequest)}.";
            logger.LogWarning("{Error} Errors: {Errors}", error, string.Join("; ", errors));

            return ServiceResult<TakeResourcesResult>.Fail(errors.Prepend(error));
        }

        // One plan per Force and one line per Asset. A repeat is a caller that built its body wrong rather than a second instruction, and guessing which of
        // the two it meant would be the handler inventing a plan.
        ServiceResult<TakeResourcesResult>? shapeRefusal = RefuseRepeats(request);

        if (shapeRefusal is not null)
        {
            return shapeRefusal;
        }

        int[] forceIds = [.. request.Forces.Select(plan => plan.UnitInstanceId)];

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        // Tracked: their movement is about to be spent, and the tile comes with them for the coordinates on the response.
        List<UnitInstance> forces = await context.UnitInstances
            .Include(force => force.CampaignMap)
            .Where(force => force.GameId == request.GameId && forceIds.Contains(force.Id))
            .ToListAsync(cancelToken);

        if (forces.Count != forceIds.Length)
        {
            string error = $"{(forceIds.Length == 1 ? "That force is" : "Those forces are")} not all in this game.";
            logger.LogWarning("Force Ids {ForceIds} were not all found in Game Id {GameId}.", string.Join(", ", forceIds), request.GameId);

            return ServiceResult<TakeResourcesResult>.NotFound(error);
        }

        UnitInstance? foreignForce = forces.Find(force => force.PlayerId != request.PlayerId);

        if (foreignForce is not null)
        {
            string error = $"Unit Instance Id {foreignForce.Id} does not belong to you.";
            logger.LogWarning("Player Id {PlayerId} tried to take resources with Unit Instance Id {UnitInstanceId}, which belongs to Player Id {OwnerPlayerId}.",
                request.PlayerId, foreignForce.Id, foreignForce.PlayerId);

            return ServiceResult<TakeResourcesResult>.Forbidden(error);
        }

        if (forces.Select(force => force.CampaignMapTileId).Distinct().Count() > 1)
        {
            const string error = "Those forces are not all on the same tile, so they cannot take from one resource together.";
            logger.LogInformation("Player Id {PlayerId} tried to take resources with forces standing on several tiles.", request.PlayerId);

            return ServiceResult<TakeResourcesResult>.Fail(error);
        }

        ServiceResult<OwnCampaignTurn> turnResult = await ownCampaignTurnService.GetOwnCampaignTurnAsync(request.GameId, request.PlayerId, "manage cargo", cancelToken);

        if (turnResult.HasSucceeded == false)
        {
            return new ServiceResult<TakeResourcesResult> { StatusCode = turnResult.StatusCode, Errors = turnResult.Errors };
        }

        int tileId = forces[0].CampaignMapTileId;

        // Read again through the one reader that decides takeability, rather than trusting what the dialog was shown: a patch may have been emptied, or a
        // yield switched off, since it opened.
        IReadOnlyDictionary<int, IReadOnlyCollection<TakeableMapResource>> takeableByTileId =
            await takeableMapResourceReader.GetForTilesAsync(context, request.GameId, request.PlayerId, [tileId], cancelToken);

        IReadOnlyCollection<TakeableMapResource> takeable = takeableByTileId.TryGetValue(tileId, out IReadOnlyCollection<TakeableMapResource>? onTile)
            ? onTile
            : [];

        // Read again for the same reason: another Force may have picked a pile up since the dialog opened.
        IReadOnlyDictionary<int, IReadOnlyCollection<TileAssetPile>> pilesByTileId =
            await tileAssetReader.GetForTilesAsync(context, request.GameId, [tileId], cancelToken);

        IReadOnlyCollection<TileAssetPile> piles = pilesByTileId.TryGetValue(tileId, out IReadOnlyCollection<TileAssetPile>? lying) ? lying : [];

        return await ApplyPlanAsync(context, request, turnResult.SuccessValue!, forces, takeable, piles, cancelToken);
    }

    /// <summary>
    /// Works out what the plan actually means, refuses it if it cannot stand, and writes it.
    /// </summary>
    /// <remarks>
    /// One transaction over every kind of change, because a half-done order is worse than none: the quantities off the piles and MapResources, the Assets out
    /// of the holds that are giving, the Assets into the holds that are receiving, the drop, and the movement off every Force that ended up with more than it
    /// started with.
    /// </remarks>
    private async Task<ServiceResult<TakeResourcesResult>> ApplyPlanAsync(
        AscendantEmpireContext context,
        TakeResourcesRequest request,
        OwnCampaignTurn turn,
        List<UnitInstance> forces,
        IReadOnlyCollection<TakeableMapResource> takeable,
        IReadOnlyCollection<TileAssetPile> piles,
        CancellationToken cancelToken)
    {
        int[] forceIds = [.. forces.Select(force => force.Id)];

        List<AssetBank> cargoBanks = await context.AssetBanks
            .Where(bank => bank.UnitInstanceId != null && forceIds.Contains(bank.UnitInstanceId!.Value))
            .ToListAsync(cancelToken);

        int[] cargoBankIds = [.. cargoBanks.Select(bank => bank.Id)];

        // Tracked, because the debits below lower these very rows and the cargo service reads them back through the change tracker.
        List<AssetBankBalance> heldBalances = cargoBankIds.Length == 0
            ? []
            : await context.AssetBankBalances
                .Where(balance => cargoBankIds.Contains(balance.AssetBankId))
                .ToListAsync(cancelToken);

        Dictionary<int, int> forceIdByBankId = cargoBanks.ToDictionary(bank => bank.Id, bank => bank.UnitInstanceId!.Value);

        Dictionary<(int ForceId, int AssetId), long> heldRawByForceAsset = heldBalances
            .Where(balance => balance.Quantity > 0)
            .ToDictionary(balance => (forceIdByBankId[balance.AssetBankId], balance.AssetId), balance => balance.Quantity);

        Dictionary<(int ForceId, int AssetId), long> plannedRawByForceAsset = request.Forces
            .SelectMany(plan => plan.Carrying.Select(line => (Key: (plan.UnitInstanceId, line.AssetId), line.Quantity)))
            .ToDictionary(line => line.Key, line => ScaledAmount.FromWhole(line.Quantity).RawValue);

        int[] involvedAssetIds =
        [
            .. plannedRawByForceAsset.Keys
                .Concat(heldRawByForceAsset.Keys)
                .Select(key => key.AssetId)
                .Distinct()
                .Order()
        ];

        Dictionary<int, AssetDescription> assetsById = await context.Assets
            .AsNoTracking()
            .Where(asset => involvedAssetIds.Contains(asset.Id))
            .Select(asset => new { asset.Id, asset.DisplayName, asset.CarryingWeight })
            .ToDictionaryAsync(
                asset => asset.Id,
                asset => new AssetDescription(asset.DisplayName, asset.CarryingWeight),
                cancelToken);

        // Scalars only off the compiled template, which is what keeps this handler's own query off the EF complex types it owns - see docs/testing.md.
        Dictionary<int, string> displayNameByForceId = await context.UnitInstances
            .AsNoTracking()
            .Where(force => force.GameId == request.GameId && forceIds.Contains(force.Id))
            .Select(force => new { force.Id, DisplayName = force.Name ?? force.UnitTemplate.Compiled!.DisplayName })
            .ToDictionaryAsync(force => force.Id, force => force.DisplayName, cancelToken);

        IReadOnlyDictionary<int, ForceCarryingCapacity> capacityByForceId =
            await forceCarryingCapacityReader.GetForForcesAsync(context, forceIds, cancelToken);

        ServiceResult<TakeResourcesResult>? planRefusal = RefusePlanThatCannotStand(
            request,
            plannedRawByForceAsset,
            heldRawByForceAsset,
            assetsById,
            capacityByForceId);

        if (planRefusal is not null)
        {
            return planRefusal;
        }

        TakeResourcesMovements movements = PlanMovements(
            forceIds,
            involvedAssetIds,
            heldRawByForceAsset,
            plannedRawByForceAsset,
            takeable,
            piles);

        // The take rules, re-run against freshly built context, for exactly the Forces that are about to end up with more than they started with - which is
        // what the button's own rules are about. Giving goods away and discarding them cost nothing, so a Force doing only that is not judged by them.
        ServiceResult<TakeResourcesResult>? availabilityRefusal = await RefuseUnavailableAsync(request, movements, cancelToken);

        if (availabilityRefusal is not null)
        {
            return availabilityRefusal;
        }

        await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(cancelToken);

        Dictionary<int, AssetBank> bankByForceId = cargoBanks.ToDictionary(bank => bank.UnitInstanceId!.Value);

        // Out before in, so a hold that is handing one Asset over and taking another on is weighed against what it is actually left carrying.
        ServiceResultBase unloadResult = await UnloadGiversAsync(context, movements, bankByForceId, cancelToken);

        if (unloadResult.HasSucceeded == false)
        {
            const string error = "The order could not be carried out, so nothing was moved.";
            logger.LogWarning("Could not unload the giving forces of a take-resources order by Player Id {PlayerId}: {Errors}",
                request.PlayerId, string.Join("; ", unloadResult.Errors));

            return ServiceResult<TakeResourcesResult>.Fail(unloadResult.Errors.Prepend(error));
        }

        ServiceResultBase loadResult = await LoadReceiversAsync(context, forces, movements, capacityByForceId, cancelToken);

        if (loadResult.HasSucceeded == false)
        {
            const string error = "The order could not be carried out, so nothing was moved.";
            logger.LogWarning("Could not load the receiving forces of a take-resources order by Player Id {PlayerId}: {Errors}",
                request.PlayerId, string.Join("; ", loadResult.Errors));

            return ServiceResult<TakeResourcesResult>.Fail(loadResult.Errors.Prepend(error));
        }

        IReadOnlyCollection<TakeResourcesResourceOutcome> charged = await ChargeInstancesAsync(
            context,
            request.GameId,
            movements,
            takeable,
            cancelToken);

        await ChargePilesAsync(context, forces[0].CampaignMapTileId, movements, cancelToken);

        TileAssetDropOutcome dropOutcome = new(new Dictionary<int, long>(), new Dictionary<int, long>(), new Dictionary<int, long>());

        if (movements.DroppedRawByAssetId.Count > 0)
        {
            ServiceResult<TileAssetDropOutcome> dropResult = await tileAssetDropService.DropAsync(
                context,
                new TileAssetDrop(
                    request.GameId,
                    request.PlayerId,
                    forces[0].CampaignMapTileId,
                    forces[0].CampaignMap.OwnedBySettlementId,
                    turn.RoundNumber,
                    takeable,
                    movements.DroppedRawByAssetId),
                cancelToken);

            if (dropResult.HasSucceeded == false || dropResult.SuccessValue is null)
            {
                const string error = "The order could not be carried out, so nothing was moved.";
                logger.LogWarning("Could not put down what a take-resources order by Player Id {PlayerId} dropped: {Errors}",
                    request.PlayerId, string.Join("; ", dropResult.Errors));

                return ServiceResult<TakeResourcesResult>.Fail(dropResult.Errors.Prepend(error));
            }

            dropOutcome = dropResult.SuccessValue;
        }

        // Loading up is the Force's whole turn, the way a split is. A Force the patch had nothing left for pays nothing: it did nothing.
        foreach (UnitInstance force in forces.Where(force => movements.HasArrivals(force.Id)))
        {
            force.CampaignMovementRemaining = 0;
        }

        await context.SaveChangesAsync(cancelToken);
        await transaction.CommitAsync(cancelToken);

        logger.LogInformation(
            "Player Id {PlayerId} redistributed cargo on Campaign Map Tile Id {TileId} with Force Ids {ForceIds}, charging {ChargedCount} map resource(s).",
            request.PlayerId, forces[0].CampaignMapTileId, string.Join(", ", forceIds), charged.Count);

        return ServiceResult<TakeResourcesResult>.Succeed(new TakeResourcesResult
        {
            XCoord = forces[0].CampaignMap.XCoord,
            YCoord = forces[0].CampaignMap.YCoord,
            Forces = DescribeForces(forces, movements, displayNameByForceId, assetsById),
            Resources = charged,
            Dropped = ToAssetLines(dropOutcome.PiledRawByAssetId, assetsById),
            Banked = ToAssetLines(dropOutcome.BankedRawByAssetId, assetsById),
            Returned = ToAssetLines(dropOutcome.ReturnedRawByAssetId, assetsById)
        });
    }

    /// <summary>
    /// Refuses a body that names the same Force or the same Asset twice.
    /// </summary>
    private ServiceResult<TakeResourcesResult>? RefuseRepeats(TakeResourcesRequest request)
    {
        int[] repeatedForceIds =
        [
            .. request.Forces
                .GroupBy(plan => plan.UnitInstanceId)
                .Where(group => group.Count() > 1)
                .Select(group => group.Key)
                .Order()
        ];

        if (repeatedForceIds.Length > 0)
        {
            string error = $"Unit Instance Id(s) {string.Join(", ", repeatedForceIds)} appear more than once in the order.";
            logger.LogWarning("Player Id {PlayerId} sent a take-resources order naming Unit Instance Id(s) {UnitInstanceIds} more than once.",
                request.PlayerId, string.Join(", ", repeatedForceIds));

            return ServiceResult<TakeResourcesResult>.Fail(error);
        }

        TakeResourcesPlannedForce? repeatedAssets = request.Forces
            .FirstOrDefault(plan => plan.Carrying.Select(line => line.AssetId).Distinct().Count() != plan.Carrying.Count);

        if (repeatedAssets is not null)
        {
            string error = $"Unit Instance Id {repeatedAssets.UnitInstanceId} names the same asset more than once in its plan.";
            logger.LogWarning("Player Id {PlayerId} sent a take-resources plan for Unit Instance Id {UnitInstanceId} naming an asset more than once.",
                request.PlayerId, repeatedAssets.UnitInstanceId);

            return ServiceResult<TakeResourcesResult>.Fail(error);
        }

        return null;
    }

    /// <summary>
    /// Refuses a plan the game could not honour whatever is on the tile: an Asset no hold can take on, or a hold loaded past its budget.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Both are a stale or hand-written body rather than an ordinary outcome - the dialog priced every drag against these same figures - so the order is
    /// refused whole rather than clamped to what would fit. A short patch is the opposite case, and is reported as a shortfall instead.
    /// </para>
    /// <para>
    /// An Asset with no Carrying Weight is barred from <i>arriving</i>, not from staying where it is, which is the line <c>IAssetBankCargoService</c> draws
    /// too: a row carrying one predates its Asset's weight, and a Force holding it has to be able to plan around it rather than be locked out of the dialog.
    /// Weighed as nothing for the same reason.
    /// </para>
    /// </remarks>
    private ServiceResult<TakeResourcesResult>? RefusePlanThatCannotStand(
        TakeResourcesRequest request,
        IReadOnlyDictionary<(int ForceId, int AssetId), long> plannedRawByForceAsset,
        IReadOnlyDictionary<(int ForceId, int AssetId), long> heldRawByForceAsset,
        IReadOnlyDictionary<int, AssetDescription> assetsById,
        IReadOnlyDictionary<int, ForceCarryingCapacity> capacityByForceId)
    {
        int[] uncarriableAssetIds =
        [
            .. plannedRawByForceAsset
                .Where(planned => planned.Value > heldRawByForceAsset.GetValueOrDefault(planned.Key))
                .Select(planned => planned.Key.AssetId)
                .Distinct()
                .Where(assetId => assetsById.GetValueOrDefault(assetId)?.CarryingWeightRaw is null)
                .Order()
        ];

        if (uncarriableAssetIds.Length > 0)
        {
            string error = $"Asset Id(s) {string.Join(", ", uncarriableAssetIds)} cannot be carried, so they cannot be planned into a hold.";
            logger.LogWarning("Player Id {PlayerId} planned Asset Id(s) {AssetIds}, which have no Carrying Weight or no catalogue row.",
                request.PlayerId, string.Join(", ", uncarriableAssetIds));

            return ServiceResult<TakeResourcesResult>.Fail(error);
        }

        foreach (TakeResourcesPlannedForce plan in request.Forces)
        {
            long capacityRaw = CarryingOf(capacityByForceId, plan.UnitInstanceId).CapacityRaw;

            long plannedWeightRaw = plan.Carrying
                .Where(line => line.Quantity > 0)
                .Sum(line => ForceCarryingCapacityCalculator.CalculateWeightRaw(
                    ScaledAmount.FromWhole(line.Quantity).RawValue,
                    assetsById.GetValueOrDefault(line.AssetId)?.CarryingWeightRaw ?? 0));

            if (plannedWeightRaw > capacityRaw)
            {
                string error = $"Unit Instance Id {plan.UnitInstanceId} cannot carry everything the order gives it.";
                logger.LogInformation(
                    "Refused a take-resources plan for Unit Instance Id {UnitInstanceId}: it weighs {PlannedWeight} against a capacity of {Capacity}.",
                    plan.UnitInstanceId,
                    ScaledAmount.FromRaw(plannedWeightRaw).ToDecimal(),
                    ScaledAmount.FromRaw(capacityRaw).ToDecimal());

                return ServiceResult<TakeResourcesResult>.Fail(error);
            }
        }

        return null;
    }

    /// <summary>
    /// Turns the plan into what actually moves: who hands over what, who receives it, what has to come off the tile, and what is dropped.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Per Asset, the Forces holding less than they planned fund the Forces holding more, in ascending Force id - so the same plan always settles the same
    /// way. Only what the selection cannot supply between them is asked of the tile, which is what stops an order charging a patch for goods that were
    /// merely moved from one hold to another. The tile's piles are asked before its MapResources.
    /// </para>
    /// <para>
    /// What a giver hands over that nobody wanted is dropped, and the drop service decides where it lands.
    /// </para>
    /// </remarks>
    private static TakeResourcesMovements PlanMovements(
        IReadOnlyCollection<int> forceIds,
        IReadOnlyCollection<int> involvedAssetIds,
        IReadOnlyDictionary<(int ForceId, int AssetId), long> heldRawByForceAsset,
        IReadOnlyDictionary<(int ForceId, int AssetId), long> plannedRawByForceAsset,
        IReadOnlyCollection<TakeableMapResource> takeable,
        IReadOnlyCollection<TileAssetPile> piles)
    {
        int[] ascendingForceIds = [.. forceIds.Order()];
        var departures = new Dictionary<(int ForceId, int AssetId), long>();
        var arrivals = new Dictionary<(int ForceId, int AssetId), long>();
        var demands = new List<TakeResourcesDemand>();
        var dropped = new Dictionary<int, long>();

        foreach (int assetId in involvedAssetIds)
        {
            Dictionary<int, long> deltaByForceId = ascendingForceIds.ToDictionary(
                forceId => forceId,
                forceId => plannedRawByForceAsset.GetValueOrDefault((forceId, assetId)) - heldRawByForceAsset.GetValueOrDefault((forceId, assetId)));

            long givePool = 0;

            foreach ((int forceId, long delta) in deltaByForceId.Where(entry => entry.Value < 0))
            {
                departures[(forceId, assetId)] = -delta;
                givePool += -delta;
            }

            foreach ((int forceId, long delta) in deltaByForceId.Where(entry => entry.Value > 0).OrderBy(entry => entry.Key))
            {
                long fromSelection = Math.Min(delta, givePool);
                givePool -= fromSelection;

                if (fromSelection > 0)
                {
                    arrivals[(forceId, assetId)] = fromSelection;
                }

                if (delta - fromSelection > 0)
                {
                    demands.Add(new TakeResourcesDemand(forceId, assetId, delta - fromSelection));
                }
            }

            if (givePool > 0)
            {
                dropped[assetId] = givePool;
            }
        }

        TakeResourcesPileAllocation pileAllocation = TakeResourcesRules.AllocateFromPiles(
            piles.ToDictionary(pile => pile.AssetId, pile => pile.QuantityRaw),
            demands);

        foreach (TakeResourcesGrant grant in pileAllocation.Grants)
        {
            (int, int) key = (grant.UnitInstanceId, grant.AssetId);
            arrivals[key] = arrivals.GetValueOrDefault(key) + grant.GrantedRaw;
        }

        TakeResourcesSupply[] supplies =
        [
            .. takeable.Select(resource => new TakeResourcesSupply(
                resource.MapResourceInstanceId,
                resource.Slot,
                resource.QuantityRaw,
                resource.Yields.ToDictionary(yield => yield.AssetId, yield => yield.AmountPerUnit)))
        ];

        TakeResourcesAllocation allocation = TakeResourcesRules.Allocate(supplies, pileAllocation.Remaining);

        foreach (TakeResourcesGrant grant in allocation.Grants.Where(grant => grant.GrantedRaw > 0))
        {
            (int, int) key = (grant.UnitInstanceId, grant.AssetId);
            arrivals[key] = arrivals.GetValueOrDefault(key) + grant.GrantedRaw;
        }

        Dictionary<(int ForceId, int AssetId), long> shortfalls = allocation.Grants
            .Where(grant => grant.ShortfallRaw > 0)
            .ToDictionary(grant => (grant.UnitInstanceId, grant.AssetId), grant => grant.ShortfallRaw);

        return new TakeResourcesMovements(departures, arrivals, shortfalls, dropped, pileAllocation.TakenRawByAssetId, allocation.Charges);
    }

    /// <summary>
    /// Refuses the order unless the take rules allow it for every Force about to receive something.
    /// </summary>
    private async Task<ServiceResult<TakeResourcesResult>?> RefuseUnavailableAsync(
        TakeResourcesRequest request,
        TakeResourcesMovements movements,
        CancellationToken cancelToken)
    {
        int[] receivingForceIds = [.. movements.Arrivals.Keys.Select(key => key.ForceId).Distinct().Order()];

        if (receivingForceIds.Length == 0)
        {
            return null;
        }

        // The whole order is the selection, so a receiver on a bare tile still sees the giver whose cargo is what offers it the action.
        ServiceResult<ForceActionAvailability> availabilityResult = await contextActionService.EvaluateActionForAsync(
            request.GameId,
            request.PlayerId,
            selectionForceIds: [.. request.Forces.Select(plan => plan.UnitInstanceId)],
            judgedForceIds: receivingForceIds,
            ForceActionType.TakeResources,
            cancelToken);

        if (availabilityResult.HasSucceeded == false || availabilityResult.SuccessValue is null)
        {
            const string error = "The order could not be judged against the forces' current situation.";
            logger.LogWarning("Could not evaluate {ActionType} for Force Ids {ForceIds}: {Errors}",
                ForceActionType.TakeResources, string.Join(", ", receivingForceIds), string.Join("; ", availabilityResult.Errors));

            return ServiceResult<TakeResourcesResult>.Fail(availabilityResult.Errors.Prepend(error));
        }

        if (availabilityResult.SuccessValue.IsEnabled == false)
        {
            logger.LogInformation("Refused {ActionType} for Force Ids {ForceIds}: {Reasons}",
                ForceActionType.TakeResources, string.Join(", ", receivingForceIds), string.Join("; ", availabilityResult.SuccessValue.DisabledReasons));

            return ServiceResult<TakeResourcesResult>.Fail(availabilityResult.SuccessValue.DisabledReasons);
        }

        return null;
    }

    /// <summary>
    /// Takes out of every hold that is giving something up.
    /// </summary>
    /// <remarks>
    /// A Force with nothing to give is left entirely alone. A Force that is giving necessarily has a cargo bank already, since it is carrying what it hands
    /// over - a missing one means the hold emptied under the order, and the debit refuses it as such.
    /// </remarks>
    private async Task<ServiceResultBase> UnloadGiversAsync(
        AscendantEmpireContext context,
        TakeResourcesMovements movements,
        IReadOnlyDictionary<int, AssetBank> bankByForceId,
        CancellationToken cancelToken)
    {
        foreach (IGrouping<int, KeyValuePair<(int ForceId, int AssetId), long>> giving in movements.Departures.GroupBy(entry => entry.Key.ForceId).OrderBy(group => group.Key))
        {
            if (!bankByForceId.TryGetValue(giving.Key, out AssetBank? bank))
            {
                string error = $"Unit Instance Id {giving.Key} is no longer carrying what the order says it is.";
                logger.LogWarning("Unit Instance Id {UnitInstanceId} has no cargo bank, so it cannot give anything up.", giving.Key);

                return Fail(error);
            }

            CargoDebit[] debits = [.. giving.Select(entry => new CargoDebit(entry.Key.AssetId, entry.Value))];

            ServiceResultBase debitResult = await assetBankCargoService.DebitAsync(context, bank, debits, cancelToken);

            if (debitResult.HasSucceeded == false)
            {
                return debitResult;
            }
        }

        return Succeed();
    }

    /// <summary>
    /// Puts into every hold that is receiving something, provisioning a cargo bank for a Force that has never carried anything.
    /// </summary>
    private async Task<ServiceResultBase> LoadReceiversAsync(
        AscendantEmpireContext context,
        IReadOnlyCollection<UnitInstance> forces,
        TakeResourcesMovements movements,
        IReadOnlyDictionary<int, ForceCarryingCapacity> capacityByForceId,
        CancellationToken cancelToken)
    {
        Dictionary<int, UnitInstance> forceById = forces.ToDictionary(force => force.Id);

        foreach (IGrouping<int, KeyValuePair<(int ForceId, int AssetId), long>> receiving in movements.Arrivals.GroupBy(entry => entry.Key.ForceId).OrderBy(group => group.Key))
        {
            UnitInstance force = forceById[receiving.Key];

            // Cargo is provisioned on first use, so a Force that has never carried anything reaches here without a bank. The get-or-create also hands back
            // one staged by an earlier Force in this very loop, which is what stops a second insert failing the unique index.
            ServiceResult<AssetBank> bankResult = await assetBankProvisioningService.ProvisionForUnitAsync(context, force, cancelToken);

            if (bankResult.HasSucceeded == false || bankResult.SuccessValue is null)
            {
                const string error = "The force's cargo could not be made ready, so nothing was moved.";
                logger.LogWarning("Could not provision a cargo bank for Unit Instance Id {UnitInstanceId}: {Errors}",
                    force.Id, string.Join("; ", bankResult.Errors));

                return Fail(bankResult.Errors.Prepend(error));
            }

            CargoCredit[] credits = [.. receiving.Select(entry => new CargoCredit(entry.Key.AssetId, entry.Value))];

            ServiceResultBase creditResult = await assetBankCargoService.CreditAsync(
                context,
                bankResult.SuccessValue,
                credits,
                ScaledAmount.FromRaw(CarryingOf(capacityByForceId, force.Id).CapacityRaw),
                cancelToken);

            if (creditResult.HasSucceeded == false)
            {
                return creditResult;
            }
        }

        return Succeed();
    }

    /// <summary>
    /// Lowers every MapResource the order drew on, and says what that cost each of them.
    /// </summary>
    /// <remarks>
    /// Read by id and game, so a tile in another game cannot be charged. Floored at zero rather than trusted to land there, exactly as
    /// <c>FoodConsumptionService</c> does: the allocation was made against a quantity read a moment ago.
    /// </remarks>
    private async Task<IReadOnlyCollection<TakeResourcesResourceOutcome>> ChargeInstancesAsync(
        AscendantEmpireContext context,
        int gameId,
        TakeResourcesMovements movements,
        IReadOnlyCollection<TakeableMapResource> takeable,
        CancellationToken cancelToken)
    {
        if (movements.Charges.Count == 0)
        {
            return [];
        }

        int[] chargedInstanceIds = [.. movements.Charges.Select(charge => charge.MapResourceInstanceId)];

        Dictionary<int, MapResourceInstance> instanceById = await context.MapResourceInstances
            .Where(row => row.GameId == gameId && chargedInstanceIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, cancelToken);

        Dictionary<int, TakeableMapResource> takeableById = takeable.ToDictionary(resource => resource.MapResourceInstanceId);
        var outcomes = new List<TakeResourcesResourceOutcome>();

        foreach (TakeResourcesCharge charge in movements.Charges)
        {
            if (!instanceById.TryGetValue(charge.MapResourceInstanceId, out MapResourceInstance? instance) || instance.Quantity is null)
            {
                logger.LogWarning("Map Resource Instance Id {MapResourceInstanceId} could not be charged in Game Id {GameId}.",
                    charge.MapResourceInstanceId, gameId);

                continue;
            }

            instance.Quantity = Math.Max(0, instance.Quantity.Value - charge.UnitsRaw);

            outcomes.Add(new TakeResourcesResourceOutcome
            {
                MapResourceInstanceId = instance.Id,
                DisplayName = takeableById[charge.MapResourceInstanceId].DisplayName,
                // Up, because a charge is a fraction of a unit wherever a yield gives more than one Asset per unit, and rounding it away would report a
                // patch that visibly shrank as untouched.
                UnitsTaken = (int)ScaledAmount.FromRaw(charge.UnitsRaw).ToWholeRoundedUp(),
                IsExhausted = instance.Quantity == 0
            });
        }

        return outcomes;
    }

    /// <summary>
    /// Lowers every pile the order drew on, removing any it emptied.
    /// </summary>
    /// <remarks>
    /// Floored at zero for the reason <see cref="ChargeInstancesAsync"/> is: the draw was worked out against a quantity read a moment ago.
    /// </remarks>
    private static async Task ChargePilesAsync(
        AscendantEmpireContext context,
        int tileId,
        TakeResourcesMovements movements,
        CancellationToken cancelToken)
    {
        if (movements.PileTakenRawByAssetId.Count == 0)
        {
            return;
        }

        int[] assetIds = [.. movements.PileTakenRawByAssetId.Keys];

        List<TileAsset> piles = await context.TileAssets
            .Where(pile => pile.CampaignMapId == tileId && assetIds.Contains(pile.AssetId))
            .ToListAsync(cancelToken);

        foreach (TileAsset pile in piles)
        {
            pile.Quantity = Math.Max(0, pile.Quantity - movements.PileTakenRawByAssetId[pile.AssetId]);

            if (pile.Quantity == 0)
            {
                context.TileAssets.Remove(pile);
            }
        }
    }

    /// <summary>
    /// What each Force came away with, in ascending Force id.
    /// </summary>
    private static IReadOnlyCollection<TakeResourcesForceOutcome> DescribeForces(
        IReadOnlyCollection<UnitInstance> forces,
        TakeResourcesMovements movements,
        IReadOnlyDictionary<int, string> displayNameByForceId,
        IReadOnlyDictionary<int, AssetDescription> assetsById)
    {
        return
        [
            .. forces
                .OrderBy(force => force.Id)
                .Select(force => new TakeResourcesForceOutcome
                {
                    UnitInstanceId = force.Id,
                    DisplayName = displayNameByForceId.GetValueOrDefault(force.Id, $"Force {force.Id}"),
                    SpentTurn = movements.HasArrivals(force.Id),
                    Gained = ToAssetLines(movements.ArrivalsFor(force.Id), assetsById),
                    GaveAway = ToAssetLines(movements.DeparturesFor(force.Id), assetsById),
                    Shortfall = ToAssetLines(movements.ShortfallsFor(force.Id), assetsById)
                })
        ];
    }

    /// <summary>
    /// Presents a set of raw per-Asset amounts as whole-unit lines, in ascending Asset id, dropping anything that rounded away to nothing.
    /// </summary>
    private static IReadOnlyCollection<TakeResourcesAssetLine> ToAssetLines(
        IReadOnlyDictionary<int, long> rawByAssetId,
        IReadOnlyDictionary<int, AssetDescription> assetsById)
    {
        return
        [
            .. rawByAssetId
                .OrderBy(entry => entry.Key)
                .Select(entry => new TakeResourcesAssetLine
                {
                    AssetId = entry.Key,
                    AssetDisplayName = assetsById.GetValueOrDefault(entry.Key)?.DisplayName ?? $"Asset {entry.Key}",
                    Amount = (int)ScaledAmount.FromRaw(entry.Value).ToWholeRoundedDown()
                })
                .Where(line => line.Amount > 0)
        ];
    }

    /// <summary>
    /// What one Force can carry, or nothing at all when the capacity read could not price it.
    /// </summary>
    /// <remarks>
    /// A Force with no compiled snapshot is the only way to miss that read, and it cannot be fielded, so this is a guard rather than a game state. Treating
    /// it as carrying nothing refuses the plan instead of letting an unbounded one through.
    /// </remarks>
    private static ForceCarryingCapacity CarryingOf(IReadOnlyDictionary<int, ForceCarryingCapacity> capacityByForceId, int forceId)
    {
        return capacityByForceId.TryGetValue(forceId, out ForceCarryingCapacity? carrying) ? carrying : ForceCarryingCapacity.None;
    }

    /// <summary>What the catalogue says about one Asset the order touches.</summary>
    /// <param name="CarryingWeightRaw">Null where the Asset cannot be carried at all, which bars it from a hold.</param>
    private sealed record AssetDescription(string DisplayName, long? CarryingWeightRaw);
}

/// <summary>
/// Everything one take-resources order moves, keyed so each half can be written and reported on its own.
/// </summary>
/// <remarks>All amounts are raw fixed-point.</remarks>
internal sealed record TakeResourcesMovements(
    IReadOnlyDictionary<(int ForceId, int AssetId), long> Departures,
    IReadOnlyDictionary<(int ForceId, int AssetId), long> Arrivals,
    IReadOnlyDictionary<(int ForceId, int AssetId), long> Shortfalls,
    IReadOnlyDictionary<int, long> DroppedRawByAssetId,
    IReadOnlyDictionary<int, long> PileTakenRawByAssetId,
    IReadOnlyList<TakeResourcesCharge> Charges)
{
    /// <summary>Whether the Force ends up with more of something than it started with, which is what costs it its turn.</summary>
    public bool HasArrivals(int forceId)
    {
        return Arrivals.Keys.Any(key => key.ForceId == forceId);
    }

    /// <summary>What arrived in one Force's hold, per Asset.</summary>
    public IReadOnlyDictionary<int, long> ArrivalsFor(int forceId)
    {
        return SliceFor(Arrivals, forceId);
    }

    /// <summary>What left one Force's hold, per Asset.</summary>
    public IReadOnlyDictionary<int, long> DeparturesFor(int forceId)
    {
        return SliceFor(Departures, forceId);
    }

    /// <summary>What one Force asked the tile for and did not get, per Asset.</summary>
    public IReadOnlyDictionary<int, long> ShortfallsFor(int forceId)
    {
        return SliceFor(Shortfalls, forceId);
    }

    private static IReadOnlyDictionary<int, long> SliceFor(IReadOnlyDictionary<(int ForceId, int AssetId), long> set, int forceId)
    {
        return set
            .Where(entry => entry.Key.ForceId == forceId)
            .ToDictionary(entry => entry.Key.AssetId, entry => entry.Value);
    }
}
