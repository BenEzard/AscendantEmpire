using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums;

namespace AscendantEmpire.Tests.Features.Maps.CampaignMaps;

/// <summary>
/// Tests for <see cref="SpottedForceReader"/>, the one read path for which Forces a Player has spotted.
/// </summary>
[TestFixture]
internal class SpottedForceReaderTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 2;

    private readonly SpottedForceReader _reader = new();

    [Test, Description("Every spotted Command comes back as a Force key, so a reader can match a Unit through its Command.")]
    public async Task ShouldReturnCommandKeysAsync()
    {
        await AddRowAsync(_PLAYER_ID, commandId: 5);
        await AddRowAsync(_PLAYER_ID, commandId: 9);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        IReadOnlySet<ForceKey> spotted = await _reader.GetSpottedAsync(context, _GAME_ID, _PLAYER_ID);

        Assert.That(spotted, Is.EquivalentTo(new[] { new ForceKey(RecordType.Command, 5), new ForceKey(RecordType.Command, 9) }));
    }

    [Test, Description("Another Player's spotting is theirs alone; it never shows a Force to this Player.")]
    public async Task ShouldReturnOnlyThatPlayersSpottingAsync()
    {
        await AddRowAsync(playerId: 3, commandId: 5);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        IReadOnlySet<ForceKey> spotted = await _reader.GetSpottedAsync(context, _GAME_ID, _PLAYER_ID);

        Assert.That(spotted, Is.Empty);
    }

    [Test, Description("Each Unit asked about counts as spotted through its own Force, so every member of a spotted Command comes back and nobody else does.")]
    public async Task ShouldReturnTheUnitsWhoseForceIsSpottedAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        context.Commands.Add(new Command { Id = 9, GameId = _GAME_ID, OwnerPlayerId = 3, CampaignMapTileId = 1 });
        await context.SaveChangesAsync();

        await AddUnitAsync(id: 5);
        await AddUnitAsync(id: 6, commandId: 9);
        await AddUnitAsync(id: 7, commandId: 9);
        await AddUnitAsync(id: 8);
        await AddRowAsync(_PLAYER_ID, TestUnits.OwnCommandIdOf(5));
        await AddRowAsync(_PLAYER_ID, commandId: 9);

        IReadOnlySet<int> spotted = await _reader.GetSpottedUnitIdsAsync(context, _GAME_ID, _PLAYER_ID, [5, 6, 7, 8]);

        Assert.That(spotted, Is.EquivalentTo(new[] { 5, 6, 7 }));
    }

    [Test, Description("A Unit is its Command as a Force.")]
    public void ShouldResolveAUnitToItsForce()
    {
        Assert.That(ForceKey.Of(unitInstanceId: 5, commandId: 9), Is.EqualTo(new ForceKey(RecordType.Command, 9)));
    }

    private async Task AddUnitAsync(int id, int? commandId = null)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        UnitInstance unit = new() { Id = id, GameId = _GAME_ID, PlayerId = 3, CampaignMapTileId = 1, UnitTemplateId = 1, InitialStrength = 10, HealthyCount = 10 };
        context.UnitInstances.Add(TestUnits.WithCommand(unit, commandId));

        await context.SaveChangesAsync();
    }

    private async Task AddRowAsync(int playerId, int commandId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerSpottedForces.Add(new PlayerSpottedForce { GameId = _GAME_ID, PlayerId = playerId, CommandId = commandId, SpottedAtRound = 1 });

        await context.SaveChangesAsync();
    }
}
