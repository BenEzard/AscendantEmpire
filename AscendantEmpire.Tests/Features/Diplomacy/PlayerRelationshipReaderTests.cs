using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Diplomacy.Services;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Enums.Games;

namespace AscendantEmpire.Tests.Features.Diplomacy;

/// <summary>
/// Tests for <see cref="PlayerRelationshipReader"/>, the one read path for which other Players somebody has met.
/// </summary>
[TestFixture]
internal class PlayerRelationshipReaderTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 10;
    private const int _OTHER_PLAYER_ID = 11;

    private readonly PlayerRelationshipReader _reader = new();

    [SetUp]
    public async Task SetUp()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.Players.AddRange(BuildPlayer(_PLAYER_ID, _GAME_ID), BuildPlayer(_OTHER_PLAYER_ID, _GAME_ID), BuildPlayer(id: 20, gameId: 2));

        await context.SaveChangesAsync();
    }

    [Test, Description("A Game started before relationships were recorded has no rows, so a missing row has to read as not met rather than as met or as an error.")]
    public async Task ShouldReadAPlayerWithNoRelationshipRowAsUnmetAsync()
    {
        await AssertReadsAsync(met: [], unmet: [_OTHER_PLAYER_ID]);
    }

    [Test, Description("The row game setup writes carries no first contact, so its existence alone must not count as having met.")]
    public async Task ShouldReadAPlayerWithNoFirstContactRoundAsUnmetAsync()
    {
        await AddRelationshipAsync(_PLAYER_ID, _OTHER_PLAYER_ID, firstContactRound: null);

        await AssertReadsAsync(met: [], unmet: [_OTHER_PLAYER_ID]);
    }

    [Test, Description("A stamped first contact is the one thing that makes another Player known.")]
    public async Task ShouldReadAPlayerWithAFirstContactRoundAsMetAsync()
    {
        await AddRelationshipAsync(_PLAYER_ID, _OTHER_PLAYER_ID, firstContactRound: 3);

        await AssertReadsAsync(met: [_OTHER_PLAYER_ID], unmet: []);
    }

    [Test, Description("A Player is never a stranger to themselves, or their own land would offer them contact with nobody.")]
    public async Task ShouldNeverListThePlayerThemselvesAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        IReadOnlySet<int> met = await _reader.GetMetPlayerIdsAsync(context, _GAME_ID, _PLAYER_ID);
        IReadOnlySet<int> unmet = await _reader.GetUnmetPlayerIdsAsync(context, _GAME_ID, _PLAYER_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(met, Has.No.Member(_PLAYER_ID));
            Assert.That(unmet, Has.No.Member(_PLAYER_ID));
        }
    }

    private async Task AssertReadsAsync(int[] met, int[] unmet)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await _reader.GetMetPlayerIdsAsync(context, _GAME_ID, _PLAYER_ID), Is.EquivalentTo(met));
            Assert.That(await _reader.GetUnmetPlayerIdsAsync(context, _GAME_ID, _PLAYER_ID), Is.EquivalentTo(unmet));
        }
    }

    private async Task AddRelationshipAsync(int playerId, int otherPlayerId, int? firstContactRound)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerRelationships.Add(new PlayerRelationship { GameId = _GAME_ID, PlayerId = playerId, OtherPlayerId = otherPlayerId, FirstContactRound = firstContactRound });

        await context.SaveChangesAsync();
    }

    private static Player BuildPlayer(int id, int gameId)
    {
        return new Player
        {
            Id = id,
            GameId = gameId,
            RulerTitle = "King",
            RulerName = $"Ruler {id}",
            FactionName = $"Faction {id}",
            PeopleName = $"People {id}",
            Demonym = $"Person {id}",
            Language = "Language",
            RulerPortraitPath = Player.DEFAULT_RULER_PORTRAIT_PATH,
            Status = PlayerStatus.Active
        };
    }
}
