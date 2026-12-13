using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.ForceOrders.ContextActions;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Features.Structures.Services;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.Domain.Enums.Structures;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.ForceOrders.Activities;

/// <summary>
/// A Force building a Settlement.
/// </summary>
/// <remarks>
/// <para>
/// Cancelling deletes the Settlement, which frees its name, and abandons the Structure, which frees the tile. An unfinished Settlement has no bank, territory or parent,
/// so there is nothing else to undo. A Structure razed to make room for it stays razed.
/// </para>
/// <para>
/// The builder keeps its movement, except one that split off its founder this same Turn: it loses what it has left, because Split Force costs a whole Turn and founding a
/// camp only to cancel it would otherwise be a free way to split.
/// </para>
/// </remarks>
internal sealed class SettlementConstructionActivity(IStructureLifecycleWriter structureLifecycleWriter) : IForceActivity
{
    public string CancelLabel => "Abandon construction";

    public bool IsUnderway(ForceActionForce force)
    {
        ArgumentNullException.ThrowIfNull(force);

        return force.IsBuilding;
    }

    public string DescribeLoss(ForceActionForce force)
    {
        ArgumentNullException.ThrowIfNull(force);

        string loss = $"The {DescribeStructure(force)} and all the work done on it will be lost, and anything cleared to make room for it will not be restored. "
            + "Its settlers stay here as their own force.";

        if (!SettlementTierRules.SplitsFromFounder(force.BuildingStructureCode))
        {
            return loss;
        }

        return $"{loss} If they split off another force this turn, they will have no movement left until your next turn.";
    }

    public string DescribeCancelled(ForceActionForce force)
    {
        ArgumentNullException.ThrowIfNull(force);

        return $"Construction of the {DescribeStructure(force)} was abandoned.";
    }

    public async Task<ServiceResultBase> CancelAsync(AscendantEmpireContext context, UnitInstance force, int playerTurnId, CancellationToken cancelToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(force);

        StructureInstance? structure = await context.StructureInstances
            .Include(s => s.Structure)
            .FirstOrDefaultAsync(s => s.Id == force.BuildingStructureInstanceId, cancelToken);

        if (structure is null)
        {
            return ServiceResultBase.Fail($"Unit Instance Id {force.Id} is not building anything.");
        }

        ServiceResultBase abandonResult = await structureLifecycleWriter.AbandonAsync(context, structure, playerTurnId, cancelToken);

        if (abandonResult.HasSucceeded == false)
        {
            return abandonResult;
        }

        Settlement? settlement = await context.Settlements.FirstOrDefaultAsync(s => s.StructureInstanceId == structure.Id, cancelToken);

        if (settlement is not null)
        {
            context.Settlements.Remove(settlement);
        }

        if (await HasSplitOffToBuildThisTurnAsync(context, force.Id, structure.Id, playerTurnId, cancelToken))
        {
            force.CampaignMovementRemaining = Math.Min(force.CampaignMovementRemaining, 0);
        }

        force.BuildingStructureInstanceId = null;

        return ServiceResultBase.Succeed();
    }

    /// <summary>
    /// Whether the builder was split off its founder this Turn, rather than being the founder itself.
    /// </summary>
    /// <remarks>
    /// A split-off builder is created after its Structure is founded; a founder necessarily existed before it. Comparing the two sequences tells them apart.
    /// </remarks>
    private static async Task<bool> HasSplitOffToBuildThisTurnAsync(
        AscendantEmpireContext context,
        int unitInstanceId,
        int structureInstanceId,
        int playerTurnId,
        CancellationToken cancelToken)
    {
        int? foundedAtSequence = await context.StructureHistory
            .Where(row => row.StructureInstanceId == structureInstanceId && row.PlayerTurnId == playerTurnId && row.EventType == StructureHistoryEventType.Founded)
            .Select(row => (int?)row.TurnSequence)
            .FirstOrDefaultAsync(cancelToken);

        if (foundedAtSequence is null)
        {
            return false;
        }

        return await context.MovementHistory.AnyAsync(
            row => row.UnitInstanceId == unitInstanceId
                && row.PlayerTurnId == playerTurnId
                && row.EventType == ForceHistoryEventType.Created
                && row.TurnSequence > foundedAtSequence,
            cancelToken);
    }

    private static string DescribeStructure(ForceActionForce force)
    {
        return force.BuildingStructureName?.ToLowerInvariant() ?? "settlement";
    }
}
