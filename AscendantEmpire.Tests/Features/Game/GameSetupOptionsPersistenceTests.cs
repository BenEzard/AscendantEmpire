using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Enums.Games;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace AscendantEmpire.Tests.Features.Game;

/// <summary>
/// Guards <see cref="GameConfiguration.SetupOptions"/>, the JSON bag holding the options a game is created with and never asked about again.
/// </summary>
/// <remarks>
/// <para>
/// In-memory rather than containerised, and deliberately so: the column is mapped through a value converter whose store type is a plain string, which is
/// what lets every provider carry it. A mapping that needed a relational engine would have pushed every future <see cref="GameConfiguration"/> test to the
/// containerised tier, so this fixture is the evidence that it does not.
/// </para>
/// </remarks>
[TestFixture]
internal sealed class GameSetupOptionsPersistenceTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;

    [Test, Description("The setup options survive a save and a re-read through the JSON converter, so the level a game recorded is the level that comes back.")]
    public async Task SetupOptionsRoundTripThroughTheJsonColumnAsync()
    {
        await using (AscendantEmpireContext write = await DbFactory.CreateDbContextAsync())
        {
            write.GameIndex.Add(BuildGame());

            write.GameConfigurations.Add(new GameConfiguration
            {
                GameId = _GAME_ID,
                EmpireBaseResearchPoints = 100,
                TechnologySpeedMultiplierPercent = 1_000,
                TechnologyFuzzinessPercent = 0,
                TechnologyCustomisation = TechnologyCustomisation.Identical,
                ResearchOverflowEnabled = false,
                UnspentResearchPointsBehaviour = UnspentResearchPointsBehaviour.Lost,
                SetupOptions = new GameSetupOptions { StartingResources = StartingResources.High }
            });

            await write.SaveChangesAsync();
        }

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        GameConfiguration configuration = await verify.GameConfigurations.AsNoTracking().SingleAsync(c => c.GameId == _GAME_ID);

        Assert.That(configuration.SetupOptions.StartingResources, Is.EqualTo(StartingResources.High));
    }

    [Test, Description("The options go into the column as named members under PascalCase keys, so the stored JSON can be read by eye rather than decoded against the enum.")]
    public async Task TheStoredJsonNamesItsLevelRatherThanNumberingItAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        ValueConverter converter = context.Model
            .FindEntityType(typeof(GameConfiguration))!
            .FindProperty(nameof(GameConfiguration.SetupOptions))!
            .GetValueConverter()!;

        object? stored = converter.ConvertToProvider(new GameSetupOptions { StartingResources = StartingResources.High });

        Assert.That(stored, Is.EqualTo("""{"StartingResources":"High"}"""));
    }

    private static GameIndex BuildGame()
    {
        return new GameIndex
        {
            Id = _GAME_ID,
            CampaignMapIndexId = 1,
            GameName = "Setup Options Game",
            NumberOfPlayers = 2,
            CreationStatus = GameCreationStatus.SetupComplete,
            PlayStatus = GamePlayStatus.InProgress,
            CreatedAt = DateTimeOffset.UtcNow,
            GenerationSeed = 1,
            BattleMapSize = 24
        };
    }
}
