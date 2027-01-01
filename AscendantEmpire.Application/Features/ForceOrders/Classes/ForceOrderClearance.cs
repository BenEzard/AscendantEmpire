using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.Units;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.ForceOrders.Classes;

/// <summary>
/// Removes the order rows that name a Unit or a Command, so it can stop taking orders or be deleted.
/// </summary>
/// <remarks>
/// <para>
/// <c>units.ForceOrders</c> holds a real foreign key to <c>Command</c>, and <c>units.ForceOrderParticipants</c> one to <c>UnitInstance</c>, both with <c>NoAction</c>. The database
/// refuses to delete a Unit or Command that either still names, so they have to go first - including the completed audit rows a split leaves behind.
/// </para>
/// <para>
/// <b>Clearing a Command deletes its orders whole</b> - their movement steps, their participants and the orders themselves - because nothing is left to carry them out. Clearing a Unit
/// removes only the participant rows naming it. The orders are its Command's or another Force's, and they keep going without it.
/// </para>
/// <para>
/// TODO: an order that loses a participant here is left describing a party that no longer exists. Cancelling or repairing such an order is the right answer and needs the order types'
/// own rules, which are not written yet.
/// </para>
/// <para>
/// Staged on the caller's context rather than executed, so it lands inside the caller's unit of work.
/// </para>
/// </remarks>
internal static class ForceOrderClearance
{
    public static async Task ClearUnitAsync(AscendantEmpireContext context, int unitInstanceId, CancellationToken cancelToken)
    {
        ForceOrderParticipant[] participations = await context.ForceOrderParticipants
            .Where(participant => participant.UnitInstanceId == unitInstanceId)
            .ToArrayAsync(cancelToken);

        context.ForceOrderParticipants.RemoveRange(participations);
    }

    public static async Task ClearCommandAsync(AscendantEmpireContext context, int commandId, CancellationToken cancelToken)
    {
        ForceOrder[] orders = await context.ForceOrders.Where(order => order.CommandId == commandId).ToArrayAsync(cancelToken);

        if (orders.Length == 0)
        {
            return;
        }

        int[] orderIds = [.. orders.Select(order => order.Id)];

        ForceOrderMovementStep[] steps = await context.ForceOrderMovementSteps
            .Where(step => orderIds.Contains(step.ForceOrderId))
            .ToArrayAsync(cancelToken);

        ForceOrderParticipant[] participants = await context.ForceOrderParticipants
            .Where(participant => orderIds.Contains(participant.ForceOrderId))
            .ToArrayAsync(cancelToken);

        context.ForceOrderMovementSteps.RemoveRange(steps);
        context.ForceOrderParticipants.RemoveRange(participants);
        context.ForceOrders.RemoveRange(orders);
    }
}
