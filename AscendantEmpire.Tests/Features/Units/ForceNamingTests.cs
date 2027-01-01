using AscendantEmpire.Application.Features.Units.Classes;
using AscendantEmpire.Domain.Enums.UnitDesigns;

namespace AscendantEmpire.Tests.Features.Units;

/// <summary>
/// Tests the name <see cref="ForceNaming"/> gives a Force.
/// </summary>
[TestFixture]
internal class ForceNamingTests
{
    [Test, Description("The Player's own name always wins, several Units are a Command, and one Unit is named for its design, with \"Command\" added only when it has officers.")]
    public void ShouldNameAForceAfterItsUnits([Values(null, "Vanguard")] string? commandName, [Values(0, 1, 2, 3)] int unitCount, [Values] LeadershipModel leadershipModel)
    {
        string nameFromUnits = (unitCount > 1, leadershipModel) switch
        {
            (true, _) => "Command",
            (false, LeadershipModel.Unled) => "Scout",
            _ => "Scout Command"
        };

        Assert.That(ForceNaming.Describe(commandName, unitCount, "Scout", leadershipModel), Is.EqualTo(commandName ?? nameFromUnits));
    }
}
