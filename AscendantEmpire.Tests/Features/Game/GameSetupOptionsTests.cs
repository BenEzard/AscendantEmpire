using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Enums.Games;

using FluentAssertions;

namespace AscendantEmpire.Tests.Features.Game;

/// <summary>
/// Guards what <see cref="GameSetupOptions"/> means before anything is stored: its defaults.
/// </summary>
/// <remarks>
/// No database, so no base class - how the record reaches its column is <see cref="GameSetupOptionsPersistenceTests"/>'s business.
/// </remarks>
[TestFixture]
internal sealed class GameSetupOptionsTests
{
    [Test, Description("A GameConfiguration built without setup options records no starting resources, so nothing has to coalesce a null to a default fixed in code.")]
    public void SetupOptionsDefaultToNoStartingResources()
    {
        new GameConfiguration().SetupOptions.StartingResources.Should().Be(StartingResources.None);
    }

    [Test, Description("An options record built without a level means None, which is what an absent startingResources field in a request body deserializes to.")]
    public void AnOptionsRecordWithNoLevelMeansNone()
    {
        new GameSetupOptions().StartingResources.Should().Be(StartingResources.None);
    }
}
