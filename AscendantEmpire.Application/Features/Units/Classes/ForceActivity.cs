namespace AscendantEmpire.Application.Features.Units.Classes;

/// <summary>
/// Whether a Unit took no actions in its current or last Turn.
/// </summary>
/// <remarks>
/// <para>
/// Judged on movement spent, not tiles left: building a Settlement or taking resources spends movement without leaving the tile, and is an action. Every
/// action lowers <c>CampaignMovementRemaining</c>, so comparing it with <c>CampaignMovementAtTurnStart</c> catches all of them without each one having
/// to record anything.
/// </para>
/// <para>
/// A Unit that opened its Turn at or below zero is still working off movement debt from a costly step, or had nothing to act with, and reads as acting.
/// </para>
/// </remarks>
internal static class ForceActivity
{
    internal static bool TookNoActions(long campaignMovementRemaining, long campaignMovementAtTurnStart)
    {
        return campaignMovementAtTurnStart > 0 && campaignMovementRemaining == campaignMovementAtTurnStart;
    }
}
