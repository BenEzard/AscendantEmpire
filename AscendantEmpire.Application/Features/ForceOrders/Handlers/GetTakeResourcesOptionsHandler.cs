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
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.ForceOrders.TakeResources;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.ForceOrders.Handlers;

/// <summary>
/// A request for what the take-resources dialog opens with: what is lying on the tile, and what each selected Force can do with it.
/// </summary>
/// <remarks>
/// <para>
/// The game and player come from the caller's token, so a player cannot read what someone else's Forces are standing on.
/// </para>
/// <para>
/// A selection, not one Force, unlike the split options. One dialog covers the whole selection: the player decides who carries what, and the arithmetic that
/// offers them that choice needs every Force's hold and capacity at once.
/// </para>
/// </remarks>
public record GetTakeResourcesOptionsRequest(
    int GameId,
    int PlayerId,
    IReadOnlyCollection<int> ForceIds
) : IRequest<ServiceResult<TakeResourcesOptions>>;

internal class GetTakeResourcesOptionsRequestValidator : Validator<GetTakeResourcesOptionsRequest>
{
    public GetTakeResourcesOptionsRequestValidator()
    {
        RuleFor(x => x.GameId)
            .GreaterThan(0).WithMessage("Game Id is required.");

        RuleFor(x => x.PlayerId)
            .GreaterThan(0).WithMessage("Player Id is required.");

        RuleFor(x => x.ForceIds)
            .NotEmpty().WithMessage("At least one Force Id is required.");
    }
}

internal class GetTakeResourcesOptionsHandler(
    ILogger<GetTakeResourcesOptionsHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    IForceActionContextBuilder contextBuilder,
    IForceCargoReader forceCargoReader,
    ITileAssetDropService tileAssetDropService
) : IRequestHandler<GetTakeResourcesOptionsRequest, ServiceResult<TakeResourcesOptions>>
{
    public async Task<ServiceResult<TakeResourcesOptions>> Handle(GetTakeResourcesOptionsRequest request, CancellationToken cancelToken)
    {
        var validator = new GetTakeResourcesOptionsRequestValidator();
        ValidationResult validationResult = validator.Validate(request);

        if (!validationResult.IsValid)
        {
            IEnumerable<string> errors = validationResult.Errors.Select(e => e.ErrorMessage);
            string error = $"Validation failed for {nameof(GetTakeResourcesOptionsRequest)}.";
            logger.LogWarning("{Error} Errors: {Errors}", error, string.Join("; ", errors));

            return ServiceResult<TakeResourcesOptions>.Fail(errors.Prepend(error));
        }

        // Read through the same builder the toolbar's own pipeline uses, which is also where takeability is decided - so the dialog cannot offer a resource
        // the button would not have appeared for, and the capacity the player drags against is the capacity the order is judged by.
        IReadOnlyCollection<ForceActionContext>? contexts = await contextBuilder.BuildAsync(
            request.GameId,
            request.PlayerId,
            request.ForceIds,
            cancelToken);

        // The builder is all-or-nothing, and deliberately folds "no such Force", "in another game", "wiped out" and "belongs to someone else" into one null.
        // Telling them apart here would let a caller probe what another player is fielding.
        if (contexts is null || contexts.Count == 0)
        {
            const string error = "Those forces are not in this game.";
            logger.LogWarning("Player Id {PlayerId} asked for the take-resources options of Force Ids {ForceIds}, which they cannot read.",
                request.PlayerId, string.Join(", ", request.ForceIds));

            return ServiceResult<TakeResourcesOptions>.NotFound(error);
        }

        // The dialog offers one tile's resources, so a selection spanning two has nothing coherent to show. The selection bar cannot produce one today;
        // refusing rather than picking a tile keeps it that way if it ever can.
        if (contexts.Select(context => context.SelectedForce.CampaignMapTileId).Distinct().Count() > 1)
        {
            const string error = "Those forces are not all on the same tile, so they cannot take from one resource together.";
            logger.LogInformation("Player Id {PlayerId} asked for take-resources options across several tiles.", request.PlayerId);

            return ServiceResult<TakeResourcesOptions>.Fail(error);
        }

        int[] forceIds = [.. contexts.Select(context => context.SelectedForce.UnitInstanceId)];

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        long gameSeed = await context.GameIndex
            .Where(game => game.Id == request.GameId)
            .Select(game => game.GenerationSeed)
            .SingleAsync(cancelToken);

        // The two facts the strategies have no use for and so are not on their context: which template drew the Force, and how large it was raised.
        Dictionary<int, ForceIdentity> identityByForceId = await context.UnitInstances
            .AsNoTracking()
            .Where(force => force.GameId == request.GameId && forceIds.Contains(force.Id))
            .Select(force => new { force.Id, force.UnitTemplateId, force.InitialStrength })
            .ToDictionaryAsync(force => force.Id, force => new ForceIdentity(force.UnitTemplateId, force.InitialStrength), cancelToken);

        IReadOnlyDictionary<int, IReadOnlyCollection<ForceCargoStack>> cargoByForceId =
            await forceCargoReader.GetForForcesAsync(context, forceIds, cancelToken);

        // Every selected Force stands on the one tile, so any context's view of it is the same view.
        ForceActionContext tileView = contexts.First();

        int? ownedBySettlementId = await context.CampaignMaps
            .Where(tile => tile.CampaignMapId == tileView.SelectedForce.CampaignMapTileId && tile.GameId == request.GameId)
            .Select(tile => tile.OwnedBySettlementId)
            .SingleOrDefaultAsync(cancelToken);

        bool dropsIntoSettlement = await tileAssetDropService.BanksIntoSettlementAsync(context, request.GameId, request.PlayerId, ownedBySettlementId, cancelToken);

        return ServiceResult<TakeResourcesOptions>.Succeed(new TakeResourcesOptions
        {
            DropsIntoSettlement = dropsIntoSettlement,
            TileAssets = DescribeTileAssets(tileView.TakeableMapResourcesOnTile, tileView.TileAssetsOnTile, gameSeed, request.PlayerId),
            Forces =
            [
                .. contexts.Select(selected => Describe(
                    selected.SelectedForce,
                    identityByForceId.GetValueOrDefault(selected.SelectedForce.UnitInstanceId, ForceIdentity.Unknown),
                    cargoByForceId.TryGetValue(selected.SelectedForce.UnitInstanceId, out IReadOnlyCollection<ForceCargoStack>? cargo) ? cargo : []))
            ]
        });
    }

    /// <summary>
    /// What is lying on the tile, pooled per Asset across every pile and every MapResource there that yields it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Each instance's quantity is fuzzed <i>before</i> it is priced through the yields, the way <c>TileFoodDisclosureReader</c> prices a patch as food: the
    /// error belongs to the patch, so applying it once and then converting keeps one estimate behind every Asset the patch gives.
    /// </para>
    /// <para>
    /// A type authored with no fuzzy range has no estimate to give, so its own quantity is reported and the line says it is not an estimate. Every seeded
    /// type carries a range, so that is a catalogue gap rather than a game state.
    /// </para>
    /// <para>A pile is goods already counted, so it adds its exact amount and never makes a line an estimate.</para>
    /// </remarks>
    private static IReadOnlyCollection<TakeResourcesTileAsset> DescribeTileAssets(
        IReadOnlyCollection<TakeableMapResource> takeable,
        IReadOnlyCollection<TileAssetPile> piles,
        long gameSeed,
        int playerId)
    {
        var pooled = new Dictionary<int, PooledTileAsset>();

        foreach (TileAssetPile pile in piles)
        {
            pooled[pile.AssetId] = new PooledTileAsset(pile.AssetDisplayName, pile.AssetIconPath, pile.QuantityRaw, pile.CarryingWeightRaw, IsEstimate: false);
        }

        foreach (TakeableMapResource resource in takeable)
        {
            long? estimateRaw = MapResourceEstimationRules.Estimate(
                gameSeed,
                resource.MapResourceInstanceId,
                playerId,
                resource.QuantityRaw,
                resource.EstimationFuzzyFactor);

            long disclosedUnitsRaw = estimateRaw ?? resource.QuantityRaw;

            foreach (TakeableMapResourceYield yield in resource.Yields)
            {
                long amountRaw = TakeResourcesRules.CalculateAssetAmountRaw(disclosedUnitsRaw, yield.AmountPerUnit);

                if (pooled.TryGetValue(yield.AssetId, out PooledTileAsset? existing))
                {
                    pooled[yield.AssetId] = existing with
                    {
                        AmountRaw = existing.AmountRaw + amountRaw,
                        IsEstimate = existing.IsEstimate || estimateRaw is not null
                    };

                    continue;
                }

                pooled[yield.AssetId] = new PooledTileAsset(
                    yield.AssetDisplayName,
                    yield.AssetIconPath,
                    amountRaw,
                    yield.CarryingWeight,
                    estimateRaw is not null);
            }
        }

        return
        [
            .. pooled
                .OrderBy(entry => entry.Key)
                .Select(entry => new TakeResourcesTileAsset
                {
                    AssetId = entry.Key,
                    AssetDisplayName = entry.Value.AssetDisplayName,
                    IconPath = entry.Value.AssetIconPath,
                    Quantity = (int)ScaledAmount.FromRaw(entry.Value.AmountRaw).ToWholeRoundedDown(),
                    CarryingWeight = ScaledAmount.FromRaw(entry.Value.CarryingWeightRaw).ToDecimal(),
                    IsEstimate = entry.Value.IsEstimate
                })
                .Where(stack => stack.Quantity > 0)
        ];
    }

    /// <summary>
    /// One Force as the dialog opens on it.
    /// </summary>
    private static TakeResourcesForceState Describe(ForceActionForce force, ForceIdentity identity, IReadOnlyCollection<ForceCargoStack> cargo)
    {
        return new TakeResourcesForceState
        {
            UnitInstanceId = force.UnitInstanceId,
            DisplayName = force.DisplayName,
            UnitTemplateId = identity.UnitTemplateId,
            HealthyCount = force.HealthyCount,
            InjuredCount = force.InjuredCount,
            InitialStrength = identity.InitialStrength,
            CampaignMovementRemaining = ScaledAmount.FromRaw(force.CampaignMovementRemaining).ToDecimal(),
            CampaignMovementPoints = ScaledAmount.FromRaw(force.CampaignMovementPoints).ToDecimal(),
            TurnRemaining = CalculateTurnRemaining(force),
            CarryingCapacity = ScaledAmount.FromRaw(force.CarryingCapacityRaw).ToDecimal(),
            CarryingCapacityPerIndividual = ScaledAmount.FromRaw(force.CarryingCapacityPerIndividualRaw).ToDecimal(),
            Carrying =
            [
                .. cargo.Select(stack => new TakeResourcesAssetStack
                {
                    AssetId = stack.AssetId,
                    AssetDisplayName = stack.AssetDisplayName,
                    IconPath = stack.AssetIconPath,
                    Quantity = (int)ScaledAmount.FromRaw(stack.QuantityRaw).ToWholeRoundedDown(),
                    CarryingWeight = ScaledAmount.FromRaw(stack.CarryingWeightRaw).ToDecimal()
                })
            ]
        };
    }

    /// <summary>
    /// How much of this round's campaign turn the Force has left, as a share of its allowance.
    /// </summary>
    /// <remarks>
    /// Capped at 1 because unspent movement carries into the next turn and can leave a Force above its own allowance - see
    /// <see cref="ForceActionForce.HasFullMovement"/>. A Force whose template grants no movement at all is treated as holding a whole turn while it has
    /// anything left, since there is no allowance to measure the remainder against.
    /// </remarks>
    private static decimal CalculateTurnRemaining(ForceActionForce force)
    {
        if (force.CampaignMovementPoints <= 0)
        {
            return force.CampaignMovementRemaining > 0 ? 1m : 0m;
        }

        return Math.Clamp(force.CampaignMovementRemaining / (decimal)force.CampaignMovementPoints, 0m, 1m);
    }

    /// <summary>What the strategies' context has no use for and the dialog does.</summary>
    private sealed record ForceIdentity(int UnitTemplateId, int InitialStrength)
    {
        /// <summary>A Force the identity read missed, which cannot happen for one the context builder answered for.</summary>
        public static ForceIdentity Unknown { get; } = new(0, 0);
    }

    /// <summary>One Asset's running total while the tile's MapResources are pooled into it.</summary>
    private sealed record PooledTileAsset(string AssetDisplayName, string AssetIconPath, long AmountRaw, long CarryingWeightRaw, bool IsEstimate);
}
