using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Diplomacy.Services;
using AscendantEmpire.Application.Features.ForceOrders.Handlers;
using AscendantEmpire.Application.Features.Game.Handlers;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Technologies.Services;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.BackendContracts.ForceOrders.MakeContact;
using AscendantEmpire.Domain.Entities.Games;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.ForceOrders.Handlers;

/// <summary>
/// Tests for <see cref="MakeContactHandler"/>: whom it introduces, what it answers for, and what it refuses.
/// </summary>
/// <remarks>
/// Containerised so that one save really carries every effect. What an introduction does is pinned in <c>FirstContactServiceTests</c>, and who is in reach in <c>ContactReachReaderTests</c>.
/// </remarks>
[TestFixture]
internal class MakeContactHandlerTests : GameSqlServerTestBase
{
    private const int _ROUND = 3;
    private const int _MAP_SIZE = 5;

    private IOwnCampaignTurnService _ownCampaignTurnService = null!;
    private MakeContactHandler _handler = null!;

    private int _gameId;
    private int _playerId;
    private int _otherPlayerId;
    private int _thirdPlayerId;
    private int _ownForceId;
    private int _otherForceId;
    private int _thirdForceId;

    [SetUp]
    public async Task SetUp()
    {
        await SeedGameAsync(_MAP_SIZE, _MAP_SIZE, 3);

        ServiceResult<int> setup = await _service.SetupGameAsync(
            new SetupGameRequest(GalleryMapId: _galleryIndexId, GameName: "Contact", NumberOfPlayers: 3, BattleMapSize: 50, GenerationSeed: null),
            CancellationToken.None);

        Assert.That(setup.HasSucceeded, Is.True, () => string.Join("; ", setup.Errors));

        _gameId = setup.SuccessValue;
        int playerTurnId = await OpenFirstPlayerTurnAsync(_gameId);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int[] playerIds = await context.Players.Where(p => p.GameId == _gameId).OrderBy(p => p.Id).Select(p => p.Id).ToArrayAsync();
        (_playerId, _otherPlayerId, _thirdPlayerId) = (playerIds[0], playerIds[1], playerIds[2]);

        // Everybody starts out of the way in the far corner, with one Force each to be placed by the test.
        await context.UnitInstances.Where(u => u.GameId == _gameId).ExecuteUpdateAsync(set => set.SetProperty(u => u.CampaignMapTileId, TileId(context, 4, 4)));

        _ownForceId = await FirstForceOfAsync(context, _playerId);
        _otherForceId = await FirstForceOfAsync(context, _otherPlayerId);
        _thirdForceId = await FirstForceOfAsync(context, _thirdPlayerId);

        await PlaceAsync(_ownForceId, 1, 1);

        _ownCampaignTurnService = Substitute.For<IOwnCampaignTurnService>();
        _ownCampaignTurnService.GetOwnCampaignTurnAsync(_gameId, _playerId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<OwnCampaignTurn>.Succeed(new OwnCampaignTurn(playerTurnId, _ROUND)));

        // No land is owned in these tests, so Sight is never asked for.
        var spottedForceReader = new SpottedForceReader();
        var relationshipReader = new PlayerRelationshipReader();

        _handler = new MakeContactHandler(
            NullLogger<MakeContactHandler>.Instance,
            DbFactory,
            _ownCampaignTurnService,
            relationshipReader,
            spottedForceReader,
            new ContactReachReader(relationshipReader, spottedForceReader, new SightDataReader(), Substitute.For<IFieldOfViewService>(), NullLogger<ContactReachReader>.Instance),
            new FirstContactService(new ExperienceAllocator(NullLogger<ExperienceAllocator>.Instance), NullLogger<FirstContactService>.Instance),
            new EncounterAnswerWriter());
    }

    [Test, Description("Several entries all reading 'An Unknown People' would be no choice at all, so one press meets everybody in reach.")]
    public async Task ShouldIntroduceEveryUnmetPlayerInReachAsync()
    {
        await PlaceAndSpotAsync(_otherForceId, 1, 1);
        await PlaceAndSpotAsync(_thirdForceId, 2, 2);

        ServiceResult<MakeContactResult> result = await MakeContactAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));
            Assert.That(result.SuccessValue?.IntroducedPlayerIds, Is.EquivalentTo(new[] { _otherPlayerId, _thirdPlayerId }));
            Assert.That(await CountMetAsync(), Is.EqualTo(4), "Both sides of both pairs.");
        }
    }

    [Test, Description("The encounter dialog is about one tile, so answering it must not introduce somebody next door the dialog never mentioned.")]
    public async Task ShouldIntroduceOnlyPlayersOnTheTileWhenAskedToAsync()
    {
        await PlaceAndSpotAsync(_otherForceId, 1, 1);
        await PlaceAndSpotAsync(_thirdForceId, 2, 2);

        ServiceResult<MakeContactResult> result = await MakeContactAsync(onlyOnSharedTile: true);

        Assert.That(result.SuccessValue?.IntroducedPlayerIds, Is.EqualTo(new[] { _otherPlayerId }));
    }

    [Test, Description("Introducing yourself answers for everybody you can see there, so the dialog does not come back for the same Forces.")]
    public async Task ShouldAnswerForEverySpottedForceOnTheTileAsync()
    {
        await PlaceAndSpotAsync(_otherForceId, 1, 1);
        await PlaceAndSpotAsync(_thirdForceId, 1, 1);

        await MakeContactAsync(onlyOnSharedTile: true);

        Assert.That(await GetAnswersAsync(), Is.EquivalentTo(new (int?, int?)[] { (_otherForceId, _ROUND), (_thirdForceId, _ROUND) }));
    }

    [Test, Description("Greeting somebody next door says nothing about an enemy already on the tile, who the Player must still be asked about.")]
    public async Task ShouldLeaveTheTileUnansweredWhenOnlyANeighbourIsMetAsync()
    {
        await PlaceAndSpotAsync(_otherForceId, 1, 1);
        await MarkMetAsync(_otherPlayerId);
        await PlaceAndSpotAsync(_thirdForceId, 2, 2);

        ServiceResult<MakeContactResult> result = await MakeContactAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.SuccessValue?.IntroducedPlayerIds, Is.EqualTo(new[] { _thirdPlayerId }));
            Assert.That((await GetAnswersAsync()).Select(answer => answer.AnsweredAtRound), Is.All.Null);
        }
    }

    [TestCase(false, Description = "Calling the endpoint directly must not tell a hidden Force from an empty map.")]
    [TestCase(true, Description = "Nor may the dialog's own version of the order.")]
    public async Task ShouldGiveTheSameRefusalForAHiddenForceAsForAnEmptyTileAsync(bool onlyOnSharedTile)
    {
        ServiceResult<MakeContactResult> withNobodyThere = await MakeContactAsync(onlyOnSharedTile);

        await PlaceAsync(_otherForceId, 1, 1);

        ServiceResult<MakeContactResult> withAHiddenForce = await MakeContactAsync(onlyOnSharedTile);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(withAHiddenForce.HasSucceeded, Is.False);
            Assert.That(withAHiddenForce.StatusCode, Is.EqualTo(withNobodyThere.StatusCode));
            Assert.That(withAHiddenForce.Errors, Is.EqualTo(withNobodyThere.Errors));
        }
    }

    [Test, Description("A second press finds nobody new and pays nothing, whichever tab it came from.")]
    public async Task ShouldRefuseASecondContactAsync()
    {
        await PlaceAndSpotAsync(_otherForceId, 1, 1);
        await MakeContactAsync();

        int pointsAfterFirst = await SumPendingPointsAsync();
        ServiceResult<MakeContactResult> second = await MakeContactAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(second.HasSucceeded, Is.False);
            Assert.That(await SumPendingPointsAsync(), Is.EqualTo(pointsAfterFirst));
        }
    }

    [Test, Description("Talking costs no movement, so the Force can still march afterwards.")]
    public async Task ShouldLeaveMovementUntouchedAsync()
    {
        await PlaceAndSpotAsync(_otherForceId, 1, 1);

        long before = await GetMovementAsync();
        await MakeContactAsync();

        Assert.That(await GetMovementAsync(), Is.EqualTo(before));
    }

    [Test, Description("Contact is an order like any other, so it waits for the Player's own Turn.")]
    public async Task ShouldRefuseOutsideThePlayersOwnTurnAsync()
    {
        await PlaceAndSpotAsync(_otherForceId, 1, 1);

        _ownCampaignTurnService.GetOwnCampaignTurnAsync(_gameId, _playerId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<OwnCampaignTurn>.Forbidden("Not your turn."));

        ServiceResult<MakeContactResult> result = await MakeContactAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(await CountMetAsync(), Is.Zero);
        }
    }

    [Test, Description("A Player can only speak through their own Forces, or the reach check could be run from anywhere on the map.")]
    public async Task ShouldRefuseAForceThatBelongsToSomebodyElseAsync()
    {
        ServiceResult<MakeContactResult> result = await _handler.Handle(new MakeContactRequest(_gameId, _playerId, [_otherForceId], OnlyOnSharedTile: false), CancellationToken.None);

        Assert.That(result.HasSucceeded, Is.False);
    }

    private Task<ServiceResult<MakeContactResult>> MakeContactAsync(bool onlyOnSharedTile = false)
    {
        return _handler.Handle(new MakeContactRequest(_gameId, _playerId, [_ownForceId], onlyOnSharedTile), CancellationToken.None);
    }

    private int TileId(AscendantEmpireContext context, int x, int y)
    {
        return context.CampaignMaps.Single(tile => tile.GameId == _gameId && tile.XCoord == x && tile.YCoord == y).CampaignMapId;
    }

    private static Task<int> FirstForceOfAsync(AscendantEmpireContext context, int playerId)
    {
        return context.UnitInstances.Where(u => u.PlayerId == playerId).OrderBy(u => u.Id).Select(u => u.Id).FirstAsync();
    }

    private async Task PlaceAsync(int unitInstanceId, int x, int y)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int tileId = TileId(context, x, y);
        await context.UnitInstances.Where(u => u.Id == unitInstanceId).ExecuteUpdateAsync(set => set.SetProperty(u => u.CampaignMapTileId, tileId));
    }

    private async Task PlaceAndSpotAsync(int unitInstanceId, int x, int y)
    {
        await PlaceAsync(unitInstanceId, x, y);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int? commandId = await context.UnitInstances.Where(unit => unit.Id == unitInstanceId).Select(unit => unit.CommandId).SingleAsync();

        context.PlayerSpottedForces.Add(new PlayerSpottedForce { GameId = _gameId, PlayerId = _playerId, CommandId = commandId, SpottedAtRound = 1 });
        await context.SaveChangesAsync();
    }

    private async Task MarkMetAsync(int otherPlayerId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        await context.PlayerRelationships
            .Where(r => (r.PlayerId == _playerId && r.OtherPlayerId == otherPlayerId) || (r.PlayerId == otherPlayerId && r.OtherPlayerId == _playerId))
            .ExecuteUpdateAsync(set => set.SetProperty(r => r.FirstContactRound, 1));
    }

    private async Task<int> CountMetAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.PlayerRelationships.CountAsync(r => r.GameId == _gameId && r.FirstContactRound != null);
    }

    private async Task<List<(int? UnitInstanceId, int? AnsweredAtRound)>> GetAnswersAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var rows = await context.PlayerSpottedForces
            .Where(s => s.PlayerId == _playerId)
            .Select(s => new { UnitInstanceId = context.UnitInstances.Where(unit => unit.CommandId == s.CommandId).Select(unit => (int?)unit.Id).Single(), s.AnsweredAtRound })
            .ToListAsync();

        return [.. rows.Select(row => (row.UnitInstanceId, row.AnsweredAtRound))];
    }

    private async Task<int> SumPendingPointsAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.PendingExperienceAccruals.SumAsync(a => a.Points);
    }

    private async Task<long> GetMovementAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.UnitInstances.Where(u => u.Id == _ownForceId).Select(u => u.CampaignMovementRemaining).SingleAsync();
    }
}
