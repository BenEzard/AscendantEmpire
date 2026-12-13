using AscendantEmpire.Application.Common;
using AscendantEmpire.BackendContracts.ForceOrders.GetForceContextActions;
using AscendantEmpire.Domain.Enums.Forces;

using Microsoft.Extensions.Logging;

namespace AscendantEmpire.Application.Features.ForceOrders.ContextActions;

/// <inheritdoc cref="IForceContextActionService"/>
internal sealed class ForceContextActionService(
    IEnumerable<IForceActionStrategy> strategies,
    IForceActionContextBuilder contextBuilder,
    ILogger<ForceContextActionService> logger) : IForceContextActionService
{
    public async Task<ServiceResultBase.ServiceResult<IReadOnlyCollection<ForceContextAction>>> GetAvailableActionsAsync(
        int gameId,
        int playerId,
        IReadOnlyCollection<int> forceIds,
        CancellationToken cancelToken)
    {
        IReadOnlyCollection<ForceActionContext>? contexts = await contextBuilder.BuildAsync(gameId, playerId, forceIds, cancelToken);

        if (contexts is null)
        {
            string error = $"{DescribeSelection(forceIds)} was not found for Player Id {playerId} in Game Id {gameId}.";
            logger.LogWarning("{Selection} was not found for Player Id {PlayerId} in Game Id {GameId}.",
                DescribeSelection(forceIds), playerId, gameId);

            return ServiceResultBase.ServiceResult<IReadOnlyCollection<ForceContextAction>>.NotFound(error);
        }

        List<ForceContextAction> actions = [];

        // Ordered by the action type's own value, so the toolbar's sequence is fixed by the enum rather than by registration order.
        foreach (IForceActionStrategy strategy in strategies.OrderBy(s => (int)s.ActionType))
        {
            cancelToken.ThrowIfCancellationRequested();

            List<(ForceActionContext Context, ForceActionAvailability? Verdict)> verdicts = [];
            bool strategyFaulted = false;

            foreach (ForceActionContext context in contexts)
            {
                try
                {
                    verdicts.Add((context, EvaluateDisablingForBuilders(strategy, context)));
                }
                catch (Exception ex)
                {
                    // One broken strategy must not cost the player their whole toolbar; drop just that action and carry on. Mirrors how the
                    // end-turn possible-action pipeline isolates its checks.
                    //
                    // A throw against any one Force drops the action for the entire selection rather than for that Force alone: a partial
                    // aggregate would silently judge fewer Forces than are selected, which is worse than an absent button.
                    logger.LogError(ex, "Force action strategy '{ActionType}' threw for Unit Instance Id {UnitInstanceId} in Game Id {GameId}.",
                        strategy.ActionType, context.SelectedForce.UnitInstanceId, gameId);

                    strategyFaulted = true;

                    break;
                }
            }

            if (strategyFaulted)
            {
                continue;
            }

            ForceActionAvailability? availability = ForceActionAggregator.Aggregate(strategy, verdicts);

            // Null means the action is structurally irrelevant to every selected Force, so it is left out of the toolbar altogether.
            if (availability is null)
            {
                continue;
            }

            actions.Add(new ForceContextAction
            {
                ActionType = strategy.ActionType,
                Label = ResolveLabel(strategy, verdicts),
                DisplayOrder = (int)strategy.ActionType,
                IsEnabled = availability.IsEnabled,
                DisabledReasons = availability.DisabledReasons,
                // A confirmation describes one Force, so a selection of several has none.
                ConfirmationMessage = verdicts.Count == 1 ? strategy.ConfirmationFor(verdicts[0].Context) : null
            });
        }

        logger.LogDebug("Resolved {Count} context action(s) for {Selection} in Game Id {GameId}.",
            actions.Count, DescribeSelection(forceIds), gameId);

        return ServiceResultBase.ServiceResult<IReadOnlyCollection<ForceContextAction>>.Succeed(actions);
    }

    public Task<ServiceResultBase.ServiceResult<ForceActionAvailability>> EvaluateActionAsync(
        int gameId,
        int playerId,
        IReadOnlyCollection<int> forceIds,
        ForceActionType actionType,
        CancellationToken cancelToken)
    {
        return EvaluateActionForAsync(gameId, playerId, selectionForceIds: forceIds, judgedForceIds: forceIds, actionType, cancelToken);
    }

    public async Task<ServiceResultBase.ServiceResult<ForceActionAvailability>> EvaluateActionForAsync(
        int gameId,
        int playerId,
        IReadOnlyCollection<int> selectionForceIds,
        IReadOnlyCollection<int> judgedForceIds,
        ForceActionType actionType,
        CancellationToken cancelToken)
    {
        IReadOnlyCollection<int> forceIds = selectionForceIds;
        IForceActionStrategy? strategy = strategies.SingleOrDefault(s => s.ActionType == actionType);

        if (strategy is null)
        {
            string error = $"No force action strategy is registered for '{actionType}'.";
            logger.LogWarning("No force action strategy is registered for '{ActionType}'.", actionType);

            return ServiceResultBase.ServiceResult<ForceActionAvailability>.NotFound(error);
        }

        IReadOnlyCollection<ForceActionContext>? contexts = await contextBuilder.BuildAsync(gameId, playerId, forceIds, cancelToken);

        if (contexts is null)
        {
            string error = $"{DescribeSelection(forceIds)} was not found for Player Id {playerId} in Game Id {gameId}.";
            logger.LogWarning("{Selection} was not found for Player Id {PlayerId} in Game Id {GameId}.",
                DescribeSelection(forceIds), playerId, gameId);

            return ServiceResultBase.ServiceResult<ForceActionAvailability>.NotFound(error);
        }

        List<(ForceActionContext Context, ForceActionAvailability? Verdict)> verdicts =
        [
            .. contexts
                .Where(context => judgedForceIds.Contains(context.SelectedForce.UnitInstanceId))
                .Select(context => (context, EvaluateDisablingForBuilders(strategy, context)))
        ];

        // A structurally irrelevant action is a hard no at execution time, not merely an absent button — so an aggregate of nothing but nulls is
        // reported as blocked rather than allowed through.
        ForceActionAvailability availability = ForceActionAggregator.Aggregate(strategy, verdicts)
            ?? ForceActionAvailability.Blocked([$"'{strategy.Label}' does not apply to this force."]);

        return ServiceResultBase.ServiceResult<ForceActionAvailability>.Succeed(availability);
    }

    /// <summary>
    /// The strategy's verdict on one Force, overruled for a Force that is building.
    /// </summary>
    /// <remarks>
    /// A builder takes no orders, so every action that applies to it is blocked here once rather than in each strategy. An action that does not apply stays null and
    /// hidden. The exception is an action marked <see cref="IForceActionStrategy.IsOfferedWhileBuilding"/>, which is how the player cancels the building.
    /// </remarks>
    private static ForceActionAvailability? EvaluateDisablingForBuilders(IForceActionStrategy strategy, ForceActionContext context)
    {
        ForceActionAvailability? verdict = strategy.Evaluate(context);

        if (verdict is null || !context.SelectedForce.IsBuilding || strategy.IsOfferedWhileBuilding)
        {
            return verdict;
        }

        return ForceActionAvailability.Blocked([$"This force is building a {context.SelectedForce.BuildingStructureName!.ToLowerInvariant()}."]);
    }

    /// <summary>The label the Forces the action applies to agree on, or the strategy's general one when they differ.</summary>
    private static string ResolveLabel(IForceActionStrategy strategy, IReadOnlyCollection<(ForceActionContext Context, ForceActionAvailability? Verdict)> verdicts)
    {
        string[] labels = [.. verdicts.Where(verdict => verdict.Verdict is not null).Select(verdict => strategy.LabelFor(verdict.Context)).Distinct()];

        return labels.Length == 1 ? labels[0] : strategy.Label;
    }

    /// <summary>Names the selection for a log line or an error, reading naturally whether it holds one Force or several.</summary>
    private static string DescribeSelection(IReadOnlyCollection<int> forceIds)
    {
        if (forceIds is null || forceIds.Count == 0)
        {
            return "An empty Force selection";
        }

        if (forceIds.Count == 1)
        {
            return $"Unit Instance Id {forceIds.First()}";
        }

        return $"Unit Instance Ids {string.Join(", ", forceIds.Order())}";
    }
}
