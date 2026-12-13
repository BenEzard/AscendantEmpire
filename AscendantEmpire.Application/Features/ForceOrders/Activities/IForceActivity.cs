using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.ForceOrders.ContextActions;
using AscendantEmpire.Domain.Entities.Units;

namespace AscendantEmpire.Application.Features.ForceOrders.Activities;

/// <summary>
/// Something a Force is engaged in across Turns, and what cancelling it costs.
/// </summary>
/// <remarks>
/// One implementation per kind of activity. Registering one is all it takes for the Cancel Activity button to cover it: the button's label, its confirmation and the
/// cancelling itself all come from here. A Force is engaged in at most one activity at a time.
/// </remarks>
internal interface IForceActivity
{
    /// <summary>What the cancel button says for this activity, e.g. "Abandon construction".</summary>
    string CancelLabel { get; }

    bool IsUnderway(ForceActionForce force);

    /// <summary>What the player is asked to confirm, saying what will be lost.</summary>
    string DescribeLoss(ForceActionForce force);

    /// <summary>What the player is told once it is cancelled.</summary>
    string DescribeCancelled(ForceActionForce force);

    /// <summary>
    /// Stages the cancellation on the caller's context.
    /// </summary>
    /// <remarks><b>Does not save.</b> The caller owns the transaction, and should discard the context on failure.</remarks>
    /// <param name="force">The Force, tracked by <paramref name="context"/>.</param>
    Task<ServiceResultBase> CancelAsync(AscendantEmpireContext context, UnitInstance force, int playerTurnId, CancellationToken cancelToken);
}
