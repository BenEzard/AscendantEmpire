using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.Units;

using Microsoft.EntityFrameworkCore;

using System.Linq.Expressions;

namespace AscendantEmpire.Application.Features.ForceOrders.Classes;

/// <summary>
/// Removes the order rows that name a Unit or a Command, so it can stop taking orders or be deleted.
/// </summary>
/// <remarks>
/// <para>
/// <c>units.ForceOrders</c> holds a real foreign key to both <c>UnitInstance</c> and <c>Command</c>, and <c>units.ForceOrderParticipants</c> one to <c>UnitInstance</c>, all with
/// <c>NoAction</c>. The database refuses to delete a Unit or Command that any of them still names, so they have to go first - including the completed audit rows a split leaves behind.
/// </para>
/// <para>
/// <b>An order issued to what is being cleared is deleted whole</b> - its movement steps, its participants and the order itself - because nothing is left to carry it out. An order
/// issued to <i>another</i> Force, or to the Unit's own Command, that merely listed the Unit as a participant keeps going, minus that participant: cancelling somebody else's order
/// because one of its members settled would be a surprise the player never asked for.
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
        await RemoveOrdersAsync(context, order => order.UnitInstanceId == unitInstanceId, cancelToken);

        ForceOrderParticipant[] participations = await context.ForceOrderParticipants
            .Where(participant => participant.UnitInstanceId == unitInstanceId)
            .ToArrayAsync(cancelToken);

        context.ForceOrderParticipants.RemoveRange(participations);
    }

    public static Task ClearCommandAsync(AscendantEmpireContext context, int commandId, CancellationToken cancelToken)
    {
        return RemoveOrdersAsync(context, order => order.CommandId == commandId, cancelToken);
    }

    private static async Task RemoveOrdersAsync(AscendantEmpireContext context, Expression<Func<ForceOrder, bool>> isIssuedToTarget, CancellationToken cancelToken)
    {
        ForceOrder[] orders = await context.ForceOrders.Where(isIssuedToTarget).ToArrayAsync(cancelToken);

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
