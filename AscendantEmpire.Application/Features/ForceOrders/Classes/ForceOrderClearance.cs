using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.Units;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.ForceOrders.Classes;

/// <summary>
/// Removes the order rows that name a Force, so it can stop taking orders or be deleted.
/// </summary>
/// <remarks>
/// <para>
/// <c>units.ForceOrders</c> and <c>units.ForceOrderParticipants</c> both hold a real foreign key to <c>UnitInstance</c> with <c>NoAction</c>, so the database refuses to
/// delete a Force that any of them still names. Destroying a Force is a hard delete, so they have to go first - including the completed audit rows a split leaves behind.
/// </para>
/// <para>
/// <b>An order issued to this Force is deleted whole</b> - its movement steps, its participants and the order itself - because nothing is left to carry it out. An order
/// issued to <i>another</i> Force that merely listed this one as a participant keeps going, minus that participant: cancelling somebody else's order because one of its
/// members settled would be a surprise the player never asked for.
/// </para>
/// <para>
/// Staged on the caller's context rather than executed, so it lands inside the caller's unit of work.
/// </para>
/// </remarks>
internal static class ForceOrderClearance
{
    public static async Task ClearAsync(AscendantEmpireContext context, int unitInstanceId, CancellationToken cancelToken)
    {
        int[] ownOrderIds = await context.ForceOrders
            .Where(order => order.UnitInstanceId == unitInstanceId)
            .Select(order => order.Id)
            .ToArrayAsync(cancelToken);

        if (ownOrderIds.Length > 0)
        {
            ForceOrderMovementStep[] steps = await context.ForceOrderMovementSteps
                .Where(step => ownOrderIds.Contains(step.ForceOrderId))
                .ToArrayAsync(cancelToken);

            context.ForceOrderMovementSteps.RemoveRange(steps);
        }

        // Covers both cases in one query: every participant row of an order being deleted, and this Force's participation in anybody else's.
        ForceOrderParticipant[] participants = await context.ForceOrderParticipants
            .Where(participant => participant.UnitInstanceId == unitInstanceId || ownOrderIds.Contains(participant.ForceOrderId))
            .ToArrayAsync(cancelToken);

        context.ForceOrderParticipants.RemoveRange(participants);

        if (ownOrderIds.Length > 0)
        {
            ForceOrder[] orders = await context.ForceOrders
                .Where(order => ownOrderIds.Contains(order.Id))
                .ToArrayAsync(cancelToken);

            context.ForceOrders.RemoveRange(orders);
        }
    }
}
