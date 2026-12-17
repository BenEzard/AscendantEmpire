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

    [Test, Description("A spotted lone Unit and a spotted Command both come back, each as its own kind of Force, so a reader can match a Unit through its Command.")]
    public async Task ShouldReturnUnitAndCommandKeysAsync()
    {
        await AddRowAsync(_PLAYER_ID, unitInstanceId: 5, commandId: null);
        await AddRowAsync(_PLAYER_ID, unitInstanceId: null, commandId: 9);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        IReadOnlySet<ForceKey> spotted = await _reader.GetSpottedAsync(context, _GAME_ID, _PLAYER_ID);

        Assert.That(spotted, Is.EquivalentTo(new[] { new ForceKey(RecordType.Unit, 5), new ForceKey(RecordType.Command, 9) }));
    }

    [Test, Description("Another Player's spotting is theirs alone; it never shows a Force to this Player.")]
    public async Task ShouldReturnOnlyThatPlayersSpottingAsync()
    {
        await AddRowAsync(playerId: 3, unitInstanceId: 5, commandId: null);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        IReadOnlySet<ForceKey> spotted = await _reader.GetSpottedAsync(context, _GAME_ID, _PLAYER_ID);

        Assert.That(spotted, Is.Empty);
    }

    [Test, Description("Each Unit asked about counts as spotted through its own Force, so every member of a spotted Command comes back and nobody else does.")]
    public async Task ShouldReturnTheUnitsWhoseForceIsSpottedAsync()
    {
        await AddUnitAsync(id: 5, commandId: null);
        await AddUnitAsync(id: 6, commandId: 9);
        await AddUnitAsync(id: 7, commandId: 9);
        await AddUnitAsync(id: 8, commandId: null);
        await AddRowAsync(_PLAYER_ID, unitInstanceId: 5, commandId: null);
        await AddRowAsync(_PLAYER_ID, unitInstanceId: null, commandId: 9);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        IReadOnlySet<int> spotted = await _reader.GetSpottedUnitIdsAsync(context, _GAME_ID, _PLAYER_ID, [5, 6, 7, 8]);

        Assert.That(spotted, Is.EquivalentTo(new[] { 5, 6, 7 }));
    }

    [Test, Description("A Unit under a Command is its Command as a Force, and a Unit in none is itself.")]
    public void ShouldResolveAUnitToItsForce()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(ForceKey.Of(unitInstanceId: 5, commandId: 9), Is.EqualTo(new ForceKey(RecordType.Command, 9)));
            Assert.That(ForceKey.Of(unitInstanceId: 5, commandId: null), Is.EqualTo(new ForceKey(RecordType.Unit, 5)));
        }
    }

    private async Task AddUnitAsync(int id, int? commandId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.UnitInstances.Add(new UnitInstance { Id = id, GameId = _GAME_ID, PlayerId = 3, CampaignMapTileId = 1, UnitTemplateId = 1, InitialStrength = 10, HealthyCount = 10, CommandId = commandId });

        await context.SaveChangesAsync();
    }

    private async Task AddRowAsync(int playerId, int? unitInstanceId, int? commandId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerSpottedForces.Add(new PlayerSpottedForce { GameId = _GAME_ID, PlayerId = playerId, UnitInstanceId = unitInstanceId, CommandId = commandId, SpottedAtRound = 1 });

        await context.SaveChangesAsync();
    }
}
