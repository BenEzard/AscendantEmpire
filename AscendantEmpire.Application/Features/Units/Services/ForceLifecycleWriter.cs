using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.ForceOrders.Classes;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Forces;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Units.Services;

/// <inheritdoc cref="IForceLifecycleWriter" />
internal class ForceLifecycleWriter(
    ILogger<ForceLifecycleWriter> logger,
    IPlayerTurnService playerTurnService,
    IAssetBankProvisioningService assetBankProvisioningService) : IForceLifecycleWriter
{
    /// <inheritdoc />
    public async Task<ServiceResult<int>> MoveAsync(
        AscendantEmpireContext context,
        IReadOnlyCollection<UnitInstance> units,
        int destinationTileId,
        int playerTurnId,
        CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(units);

        int[] unitInstanceIds = [.. units.Select(unit => unit.Id)];

        try
        {
            List<EntityEntry<UnitInstance>> entries = [.. units.Select(unit => context.Entry(unit))];

            foreach (EntityEntry<UnitInstance> entry in entries)
            {
                ServiceResultBase? trackingRefusal = RefuseUnlessTrackedAsExisting(entry, "moved");
                if (trackingRefusal is not null)
                {
                    return ServiceResult<int>.Fail(trackingRefusal.Errors);
                }

                if (entry.Property(unit => unit.CampaignMapTileId).CurrentValue == destinationTileId)
                {
                    logger.LogWarning("Unit Instance Id {UnitInstanceId} is already on Campaign Map Tile Id {TileId}, so there is no move to record.", entry.Entity.Id, destinationTileId);

                    return ServiceResult<int>.Fail($"Unit Instance Id {entry.Entity.Id} is already on Campaign Map Tile Id {destinationTileId}, so there is no move to record.");
                }
            }

            // Allocated before anything is staged, so a refusal leaves the context exactly as the caller handed it over.
            ServiceResult<TurnSequenceBlock> sequenceResult = await playerTurnService.AllocateSequenceAsync(context, playerTurnId, count: 1, cancelToken);

            if (sequenceResult.HasSucceeded == false)
            {
                return ServiceResult<int>.Fail(RefuseForMissingSequence(sequenceResult, "move", unitInstanceIds, playerTurnId).Errors);
            }

            int turnSequence = sequenceResult.SuccessValue.First;

            foreach (EntityEntry<UnitInstance> entry in entries)
            {
                // Read through the tracker rather than off the entity, which is the same value today but is the one the tracker will save.
                int originTileId = entry.Property(unit => unit.CampaignMapTileId).CurrentValue;

                // The property is init-only, so this is the one place a tracked Unit's tile can be changed. Setting it through the entry also marks it modified for the caller's save.
                entry.Property(unit => unit.CampaignMapTileId).CurrentValue = destinationTileId;

                context.MovementHistory.Add(BuildRow(
                    entry.Entity,
                    ForceHistoryEventType.Moved,
                    fromTileId: originTileId,
                    tileId: destinationTileId,
                    playerTurnId: playerTurnId,
                    turnSequence: turnSequence));
            }

            return ServiceResult<int>.Succeed(turnSequence);
        }
        catch (Exception ex)
        {
            string ids = string.Join(", ", unitInstanceIds);
            logger.LogError(ex, "An error occurred while moving Unit Instance Ids {UnitInstanceIds} to Campaign Map Tile Id {TileId}.", ids, destinationTileId);

            return ServiceResult<int>.Fail($"An error occurred while moving Unit Instance Ids {ids} to Campaign Map Tile Id {destinationTileId}.");
        }
    }

    /// <inheritdoc />
    public async Task<ServiceResultBase> CreateAsync(AscendantEmpireContext context, IReadOnlyCollection<UnitInstance> forces, int? playerTurnId, CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(forces);

        if (forces.Count == 0)
        {
            return ServiceResultBase.Succeed();
        }

        // An id means the Force has been inserted already. Adding it again would try to insert a row with an explicit identity value and fail in the database, which is a worse place to learn it.
        if (forces.Any(force => force.Id != 0))
        {
            string error = "Only new Forces can be created. Forces that already have an id exist in the database.";
            logger.LogError("{Error} Unit Instance Ids: {UnitInstanceIds}", error, string.Join(", ", forces.Where(force => force.Id != 0).Select(force => force.Id)));

            return ServiceResultBase.Fail(error);
        }

        // A new Command has no id until it is saved with its Units, so either the id or the navigation will do.
        int[] templateIdsWithoutACommand = [.. forces.Where(force => force.CommandId is null && force.Command is null).Select(force => force.UnitTemplateId)];

        if (templateIdsWithoutACommand.Length > 0)
        {
            logger.LogError("Refused to create Units of Unit Template Ids {UnitTemplateIds}, because they are in no Command.", string.Join(", ", templateIdsWithoutACommand));

            return ServiceResultBase.Fail("Every new Unit must be in a Command.");
        }

        try
        {
            // Placed outside any Turn: nothing to stamp a row with, and nobody who could have watched. One ordinary save, and no transaction for it to need.
            if (playerTurnId is not int turnId)
            {
                context.UnitInstances.AddRange(forces);
                await context.SaveChangesAsync(cancelToken);

                return ServiceResultBase.Succeed();
            }

            // Allocated before the transaction opens and before anything is added, so a refusal writes nothing. Where the caller already has a transaction open, the allocation joins it.
            ServiceResult<TurnSequenceBlock> sequenceResult = await playerTurnService.AllocateSequenceAsync(context, turnId, count: 1, cancelToken);

            if (sequenceResult.HasSucceeded == false)
            {
                return RefuseForMissingSequence(sequenceResult, "creation", unitInstanceIds: [], turnId);
            }

            int turnSequence = sequenceResult.SuccessValue.First;

            // Two saves have to land together: the Forces, to learn their ids, then the rows carrying them. A caller already inside a transaction keeps ownership of it - committing or rolling back
            // their transaction from in here would take decisions about writes that are not ours. Otherwise this opens one, and disposing it uncommitted rolls both saves back.
            await using IDbContextTransaction? ownTransaction = context.Database.CurrentTransaction is null
                ? await context.Database.BeginTransactionAsync(cancelToken)
                : null;

            context.UnitInstances.AddRange(forces);
            await context.SaveChangesAsync(cancelToken);

            context.MovementHistory.AddRange(forces.Select(force => BuildRow(
                force,
                ForceHistoryEventType.Created,
                fromTileId: null,
                tileId: force.CampaignMapTileId,
                playerTurnId: turnId,
                turnSequence: turnSequence)));

            await context.SaveChangesAsync(cancelToken);

            if (ownTransaction is not null)
            {
                await ownTransaction.CommitAsync(cancelToken);
            }

            return ServiceResultBase.Succeed();
        }
        catch (Exception ex)
        {
            string error = $"An error occurred while creating {forces.Count} Force(s).";
            logger.LogError(ex, "{Error} Player Turn Id: {PlayerTurnId}.", error, playerTurnId);

            return ServiceResultBase.Fail(error);
        }
    }

    /// <inheritdoc />
    public Task<ServiceResultBase> DestroyAsync(AscendantEmpireContext context, UnitInstance force, int playerTurnId, CancellationToken cancelToken = default)
    {
        return RemoveAsync(context, force, playerTurnId, ForceHistoryEventType.Destroyed, pastParticiple: "destroyed", action: "destruction", cancelToken);
    }

    /// <inheritdoc />
    public Task<ServiceResultBase> AbsorbAsync(AscendantEmpireContext context, UnitInstance force, int playerTurnId, CancellationToken cancelToken = default)
    {
        return RemoveAsync(context, force, playerTurnId, ForceHistoryEventType.Absorbed, pastParticiple: "absorbed", action: "absorption", cancelToken);
    }

    /// <summary>
    /// Stages a Force's deletion and the row that says why it is gone, with its orders and the Command it was the last Unit of.
    /// </summary>
    /// <param name="pastParticiple">How the removal reads in a refusal - "destroyed", "absorbed".</param>
    /// <param name="action">The removal as a noun - "destruction", "absorption".</param>
    private async Task<ServiceResultBase> RemoveAsync(
        AscendantEmpireContext context,
        UnitInstance force,
        int playerTurnId,
        ForceHistoryEventType eventType,
        string pastParticiple,
        string action,
        CancellationToken cancelToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(force);

        try
        {
            EntityEntry<UnitInstance> entry = context.Entry(force);

            ServiceResultBase? trackingRefusal = RefuseUnlessTrackedAsExisting(entry, pastParticiple);
            if (trackingRefusal is not null)
            {
                return trackingRefusal;
            }

            ServiceResult<TurnSequenceBlock> sequenceResult = await playerTurnService.AllocateSequenceAsync(context, playerTurnId, count: 1, cancelToken);

            if (sequenceResult.HasSucceeded == false)
            {
                return RefuseForMissingSequence(sequenceResult, action, [force.Id], playerTurnId);
            }

            // The cargo bank goes with its carriers: its foreign key to the Unit would refuse the delete below.
            ServiceResultBase cargoResult = await assetBankProvisioningService.RemoveForUnitAsync(context, force.Id, cancelToken);

            if (cargoResult.HasSucceeded == false)
            {
                string cargoError = $"Unit Instance Id {force.Id}'s cargo could not be disposed of, so it has not been {pastParticiple}.";
                logger.LogError("{Error} Errors: {Errors}", cargoError, string.Join("; ", cargoResult.Errors));

                return ServiceResultBase.Fail(cargoResult.Errors.Prepend(cargoError));
            }

            // Staged only once nothing can refuse the removal, and before the Force is removed, while every value it copies is still to hand. It keeps the Force's id after the delete, since that
            // column is not a foreign key.
            context.MovementHistory.Add(BuildRow(
                force,
                eventType,
                fromTileId: null,
                tileId: entry.Property(f => f.CampaignMapTileId).CurrentValue,
                playerTurnId: playerTurnId,
                turnSequence: sequenceResult.SuccessValue.First));

            await ForceOrderClearance.ClearUnitAsync(context, force.Id, cancelToken);

            int? commandId = force.CommandId;

            context.UnitInstances.Remove(force);

            if (commandId is int leftCommandId)
            {
                await RemoveCommandIfEmptyAsync(context, leftCommandId, cancelToken);
            }

            return ServiceResultBase.Succeed();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "An error occurred during the {Action} of Unit Instance Id {UnitInstanceId}.", action, force.Id);

            return ServiceResultBase.Fail($"An error occurred during the {action} of Unit Instance Id {force.Id}.");
        }
    }

    /// <summary>
    /// Stages the deletion of a Command and its orders once no Unit is left in it.
    /// </summary>
    /// <remarks>
    /// Membership is judged on the change tracker after loading the members into it, because several Units can be removed before one save and the database still returns those. A Unit with
    /// no troops that is not being deleted is still a member.
    /// </remarks>
    private static async Task RemoveCommandIfEmptyAsync(AscendantEmpireContext context, int commandId, CancellationToken cancelToken)
    {
        await context.UnitInstances.Where(unit => unit.CommandId == commandId).LoadAsync(cancelToken);

        // Local leaves out entities marked for deletion.
        if (context.UnitInstances.Local.Any(unit => unit.CommandId == commandId))
        {
            return;
        }

        Command? emptiedCommand = await context.Commands.SingleOrDefaultAsync(command => command.Id == commandId, cancelToken);

        if (emptiedCommand is null)
        {
            return;
        }

        await ForceOrderClearance.ClearCommandAsync(context, commandId, cancelToken);

        context.Commands.Remove(emptiedCommand);
    }

    /// <summary>
    /// Refuses a Force the context is not tracking as an existing row.
    /// </summary>
    /// <remarks>
    /// Unchanged or Modified are the only states that mean "a row in the database, tracked here". A detached Force would have its tile changed on an object the save never looks at, an added one has
    /// not been created - and so was not created through this writer - and a deleted one is already on its way out. Each of those is a caller bug, so it is logged as an error.
    /// </remarks>
    /// <param name="pastParticiple">How the refused action reads in the message - "moved", "destroyed".</param>
    /// <returns><see langword="null"/> when the Force is tracked as an existing row; otherwise the failure to answer with.</returns>
    private ServiceResultBase? RefuseUnlessTrackedAsExisting(EntityEntry<UnitInstance> entry, string pastParticiple)
    {
        if (entry.State is EntityState.Unchanged or EntityState.Modified)
        {
            return null;
        }

        string error = $"Unit Instance Id {entry.Entity.Id} cannot be {pastParticiple}: the context is tracking it as {entry.State}, not as an existing Force.";
        logger.LogError("{Error}", error);

        return ServiceResultBase.Fail(error);
    }

    /// <summary>
    /// Turns a failed sequence allocation into the writer's own refusal, keeping the allocator's reasons.
    /// </summary>
    /// <remarks>
    /// Logged as a warning rather than an error: the allocator has already logged its own failure, and the usual cause - a Turn that has just been closed - is a race rather than a fault.
    /// </remarks>
    private ServiceResultBase RefuseForMissingSequence(ServiceResult<TurnSequenceBlock> sequenceResult, string action, IEnumerable<int> unitInstanceIds, int playerTurnId)
    {
        string error = $"No sequence number could be allocated from Player Turn Id {playerTurnId}, so the {action} was not recorded and has not been made.";

        logger.LogWarning(
            "No sequence number could be allocated from Player Turn Id {PlayerTurnId}, so the {Action} was not made. Unit Instance Ids: {UnitInstanceIds}. Allocator errors: {Errors}",
            playerTurnId,
            action,
            string.Join(", ", unitInstanceIds),
            string.Join("; ", sequenceResult.Errors));

        return ServiceResultBase.Fail(sequenceResult.Errors.Prepend(error));
    }

    /// <summary>
    /// Builds one history row for a Force, copying the owner, template and Command off it so the row still says what the Force was after it has gone.
    /// </summary>
    private static MovementHistory BuildRow(UnitInstance force, ForceHistoryEventType eventType, int? fromTileId, int tileId, int playerTurnId, int turnSequence)
    {
        return new MovementHistory
        {
            GameId = force.GameId,
            UnitInstanceId = force.Id,
            PlayerId = force.PlayerId,
            UnitTemplateId = force.UnitTemplateId,
            CommandId = force.CommandId,
            EventType = eventType,
            FromCampaignMapTileId = fromTileId,
            CampaignMapTileId = tileId,
            PlayerTurnId = playerTurnId,
            TurnSequence = turnSequence
        };
    }
}
