using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Forces;

namespace AscendantEmpire.Application.Features.Units.Classes;

/// <summary>
/// Which Movement Modes a Force counts as being in: its current one, and every other it has acted in since its Turn opened.
/// </summary>
internal static class MovementModeRules
{
    /// <summary>
    /// The mode a Force is in now. A builder is always Unafraid, whatever its Command holds.
    /// </summary>
    internal static MovementMode CurrentMode(MovementMode commandMode, bool isBuilding)
    {
        return isBuilding ? MovementMode.Unafraid : commandMode;
    }

    /// <summary>
    /// Every mode that counts when a Force is rolled for, or watches.
    /// </summary>
    internal static MovementModes ModesInEffect(MovementModes actedModes, MovementMode commandMode, bool isBuilding)
    {
        return actedModes | ToFlag(CurrentMode(commandMode, isBuilding));
    }

    /// <summary>
    /// Records the Command's mode as acted in if any of its Units has acted since entering it. Call before the mode changes or building starts.
    /// </summary>
    internal static void LeaveMode(Command command, ICollection<UnitInstance> units)
    {
        command.ActedMovementModes = ModesActedIn(command, units);

        foreach (UnitInstance unit in units)
        {
            unit.CampaignMovementAtModeEntry = unit.CampaignMovementRemaining;
        }
    }

    /// <summary>
    /// Whether the Command has acted this Turn in any mode but Stealth, so that Stealth cannot hide it until its next Turn.
    /// </summary>
    internal static bool HasActedOutsideStealth(Command command, ICollection<UnitInstance> units)
    {
        return (ModesActedIn(command, units) & ~MovementModes.Stealth) != MovementModes.None;
    }

    /// <summary>
    /// Every mode the Command has acted in since its Turn opened, including its current one if any of its Units has acted since entering it.
    /// </summary>
    /// <remarks>
    /// Judged on movement spent, as <see cref="ForceActivity"/> is, so no action has to record anything itself. A wiped-out Unit is ignored, because its
    /// movement is no longer replenished and would read as having acted for good.
    /// </remarks>
    private static MovementModes ModesActedIn(Command command, ICollection<UnitInstance> units)
    {
        bool hasActedInCurrentMode = units.Any(unit => unit.HealthyCount + unit.InjuredCount > 0 && unit.CampaignMovementRemaining != unit.CampaignMovementAtModeEntry);

        return hasActedInCurrentMode ? command.ActedMovementModes | ToFlag(command.MovementMode) : command.ActedMovementModes;
    }

    private static MovementModes ToFlag(MovementMode movementMode)
    {
        return (MovementModes)(1 << (int)movementMode);
    }
}
