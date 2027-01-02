using AscendantEmpire.Application.Features.Units.Classes;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Forces;

namespace AscendantEmpire.Tests.Features.Units;

/// <summary>
/// Pure unit tests for <see cref="MovementModeRules"/>, which decides the Movement Modes a Force counts as being in.
/// </summary>
[TestFixture]
internal class MovementModeRulesTests
{
    [Test, Description("A mode left behind still counts only if a Unit acted in it, one Unit acting counts for the whole Command, and a mode already recorded is never lost.")]
    public void ShouldRememberAModeOnlyWhenAnyUnitActedInIt([Values] MovementMode left, [Values] MovementMode entered, [Values] bool hasActed)
    {
        var acting = new UnitInstance { HealthyCount = 10, CampaignMovementAtModeEntry = 1_000, CampaignMovementRemaining = hasActed ? 500 : 1_000 };
        var idle = new UnitInstance { HealthyCount = 10, CampaignMovementAtModeEntry = 2_000, CampaignMovementRemaining = 2_000 };
        var command = new Command { MovementMode = left };

        MovementModeRules.LeaveMode(command, [acting, idle]);
        command.MovementMode = entered;
        MovementModes afterFirst = ModesOf(command);

        // Nothing is spent in the second mode, so leaving it adds nothing.
        MovementModeRules.LeaveMode(command, [acting, idle]);
        command.MovementMode = left;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(afterFirst, Is.EqualTo(hasActed ? Flag(left) | Flag(entered) : Flag(entered)));
            Assert.That(ModesOf(command), Is.EqualTo(Flag(left)));
        }
    }

    [Test, Description("A wiped-out Unit is never replenished, so the movement it once spent must not count as acting in every later mode.")]
    public void ShouldIgnoreAWipedOutUnit()
    {
        var command = new Command { MovementMode = MovementMode.ForcedMarch };

        MovementModeRules.LeaveMode(command, [new UnitInstance { HealthyCount = 0, CampaignMovementAtModeEntry = 1_000, CampaignMovementRemaining = 0 }]);

        Assert.That(command.ActedMovementModes, Is.EqualTo(MovementModes.None));
    }

    [Test, Description("A builder is Unafraid in place of its Command's mode, and still counts as every mode it acted in first.")]
    public void ShouldCountABuilderAsUnafraid([Values] MovementMode commandMode, [Values] MovementMode acted)
    {
        Assert.That(MovementModeRules.ModesInEffect(Flag(acted), commandMode, isBuilding: true), Is.EqualTo(Flag(acted) | MovementModes.Unafraid));
    }

    private static MovementModes ModesOf(Command command)
    {
        return MovementModeRules.ModesInEffect(command.ActedMovementModes, command.MovementMode, isBuilding: false);
    }

    private static MovementModes Flag(MovementMode mode)
    {
        return Enum.Parse<MovementModes>(mode.ToString());
    }
}
