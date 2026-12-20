using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Diplomacy.Services;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Technologies.Classes;
using AscendantEmpire.Application.Features.Technologies.Services;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Technologies;
using AscendantEmpire.Domain.Enums;
using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.Domain.Enums.Notifications;
using AscendantEmpire.Tests.Features.Turns.Services;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Diplomacy;

/// <summary>
/// Tests for <see cref="FirstContactService"/>, which introduces two Players to each other.
/// </summary>
/// <remarks>
/// Containerised because paying once for two simultaneous requests rests on a concurrency token and a primary key, which the in-memory provider does not enforce together with a rollback.
/// </remarks>
[TestFixture]
internal class FirstContactServiceTests : PlayerTurnTestBase
{
    private const int _CONTACT_ROUND = 4;
    private const int _FORCE_ID = 900;

    private readonly FirstContactService _service = new(new ExperienceAllocator(NullLogger<ExperienceAllocator>.Instance), NullLogger<FirstContactService>.Instance);

    private int _playerTurnId;

    [SetUp]
    public async Task SetUp()
    {
        _playerTurnId = await OpenTurnAsync(CampaignQueueId, FirstPlayerId);
    }

    [Test, Description("Contact is mutual, so each side's own record carries the Round and neither has to infer it from the other's.")]
    public async Task ShouldStampBothSidesOfTheRelationshipWithTheRoundAsync()
    {
        await SeedDiplomacyAsync();
        await AddUnmetRelationshipsAsync(FirstPlayerId, SecondPlayerId);

        ServiceResult<IReadOnlyCollection<int>> result = await IntroduceAsync(SecondPlayerId);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        List<PlayerRelationship> relationships = await context.PlayerRelationships.ToListAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.SuccessValue, Is.EqualTo(new[] { SecondPlayerId }));
            Assert.That(relationships, Has.Count.EqualTo(2));
            Assert.That(relationships.Select(r => r.FirstContactRound), Is.All.EqualTo(_CONTACT_ROUND));
        }
    }

    [Test, Description("Both peoples learn from meeting, and the one who made the approach learns more.")]
    public async Task ShouldAccrueDiplomacyExperienceToBothPlayersAsync()
    {
        await SeedDiplomacyAsync();
        await IntroduceAsync(SecondPlayerId);

        await AssertPendingPointsAsync((FirstPlayerId, 18), (SecondPlayerId, 9));
    }

    [Test, Description("Meeting two peoples at once is two introductions, so the initiator is paid for each in their one accrual row.")]
    public async Task ShouldAccrueOnceForEachPeopleMetAsync()
    {
        await SeedDiplomacyAsync();
        int thirdPlayerId = await AddThirdPlayerAsync();

        await IntroduceAsync(SecondPlayerId, thirdPlayerId);

        await AssertPendingPointsAsync((FirstPlayerId, 36), (SecondPlayerId, 9), (thirdPlayerId, 9));
    }

    [Test, Description("A Game started before relationships were recorded has no rows to stamp, and its Players must still be able to meet.")]
    public async Task ShouldIntroducePlayersWhoHaveNoRelationshipRowsAsync()
    {
        await SeedDiplomacyAsync();

        await IntroduceAsync(SecondPlayerId);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        List<PlayerRelationship> relationships = await context.PlayerRelationships.ToListAsync();

        Assert.That(
            relationships.Select(r => (r.GameId, r.PlayerId, r.OtherPlayerId, r.FirstContactRound)),
            Is.EquivalentTo(new[] { (GameId, FirstPlayerId, SecondPlayerId, (int?)_CONTACT_ROUND), (GameId, SecondPlayerId, FirstPlayerId, (int?)_CONTACT_ROUND) }));
    }

    [Test, Description("A Force cannot introduce itself and stay hidden, and the other Player has not yet answered for it, so they are free to be asked.")]
    public async Task ShouldRevealTheForceThatMadeContactAsync()
    {
        await SeedDiplomacyAsync();
        await IntroduceAsync(SecondPlayerId);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        PlayerSpottedForce spotted = await context.PlayerSpottedForces.SingleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(spotted.PlayerId, Is.EqualTo(SecondPlayerId));
            Assert.That(spotted.UnitInstanceId, Is.EqualTo(_FORCE_ID));
            Assert.That(spotted.CommandId, Is.Null);
            Assert.That(spotted.SpottedAtRound, Is.EqualTo(_CONTACT_ROUND));
            Assert.That(spotted.SpottedOnPlayerTurnId, Is.EqualTo(_playerTurnId));
            Assert.That(spotted.AnsweredAtRound, Is.Null);
        }
    }

    [Test, Description("A Player who had already spotted the Force keeps that spotting as it was, since a second row for one Force is refused by the database.")]
    public async Task ShouldNotDuplicateASpottingTheOtherPlayerAlreadyHasAsync()
    {
        await SeedDiplomacyAsync();

        await using (AscendantEmpireContext seed = await DbFactory.CreateDbContextAsync())
        {
            seed.PlayerSpottedForces.Add(new PlayerSpottedForce { GameId = GameId, PlayerId = SecondPlayerId, UnitInstanceId = _FORCE_ID, SpottedAtRound = 2 });
            await seed.SaveChangesAsync();
        }

        await IntroduceAsync(SecondPlayerId);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Assert.That((await context.PlayerSpottedForces.SingleAsync()).SpottedAtRound, Is.EqualTo(2));
    }

    [Test, Description("The Player who made contact sees the introduction there and then, so only the other one needs telling.")]
    public async Task ShouldNotifyOnlyTheOtherPlayerAsync()
    {
        await SeedDiplomacyAsync();
        await IntroduceAsync(SecondPlayerId);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        PlayerNotification notification = await context.PlayerNotifications.SingleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(notification.PlayerId, Is.EqualTo(SecondPlayerId));
            Assert.That(notification.NotificationType, Is.EqualTo(PlayerNotificationType.FirstContact));
            Assert.That(notification.SubjectType, Is.EqualTo(PlayerNotificationSubjectType.Player));
            Assert.That(notification.SubjectId, Is.EqualTo(FirstPlayerId));
            Assert.That(notification.RoundNumber, Is.EqualTo(_CONTACT_ROUND));
        }
    }

    [Test, Description("People meet once, so a second introduction fails and pays neither side again.")]
    public async Task ShouldPayNothingForAPlayerAlreadyMetAsync()
    {
        await SeedDiplomacyAsync();
        await IntroduceAsync(SecondPlayerId);

        ServiceResult<IReadOnlyCollection<int>> second = await IntroduceAsync(SecondPlayerId);

        Assert.That(second.HasSucceeded, Is.False);
        await AssertPendingPointsAsync((FirstPlayerId, 18), (SecondPlayerId, 9));
    }

    [TestCase(true, Description = "Two tabs both read the pair as unmet, and the concurrency token lets only one of them save.")]
    [TestCase(false, Description = "With no rows to stamp, the second insert hits the key, so a Game from before relationships is covered too.")]
    public async Task ShouldPayOnlyOnceWhenTwoRequestsRaceAsync(bool hasRelationshipRows)
    {
        await SeedDiplomacyAsync();

        if (hasRelationshipRows)
        {
            await AddUnmetRelationshipsAsync(FirstPlayerId, SecondPlayerId);
        }

        await using AscendantEmpireContext first = await DbFactory.CreateDbContextAsync();
        await using AscendantEmpireContext second = await DbFactory.CreateDbContextAsync();

        await _service.IntroduceAsync(first, Contact(SecondPlayerId));
        await _service.IntroduceAsync(second, Contact(SecondPlayerId));

        await first.SaveChangesAsync();

        Assert.That(async () => await second.SaveChangesAsync(), Throws.InstanceOf<DbUpdateException>());
        await AssertPendingPointsAsync((FirstPlayerId, 18), (SecondPlayerId, 9));
    }

    [Test, Description("An introduction that cannot pay is refused whole, or the pair would be stamped as met with their experience lost for good.")]
    public async Task ShouldStageNothingWhenTheDiplomacyExperienceTypeIsNotSeededAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        ServiceResult<IReadOnlyCollection<int>> result = await _service.IntroduceAsync(context, Contact(SecondPlayerId));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(context.ChangeTracker.HasChanges(), Is.False);
        }
    }

    private FirstContact Contact(params int[] otherPlayerIds)
    {
        return new FirstContact(GameId, FirstPlayerId, otherPlayerIds, [new ForceKey(RecordType.Unit, _FORCE_ID)], _CONTACT_ROUND, _playerTurnId);
    }

    private async Task<ServiceResult<IReadOnlyCollection<int>>> IntroduceAsync(params int[] otherPlayerIds)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        ServiceResult<IReadOnlyCollection<int>> result = await _service.IntroduceAsync(context, Contact(otherPlayerIds));

        await context.SaveChangesAsync();

        return result;
    }

    private async Task SeedDiplomacyAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.ExperienceTypes.Add(new ExperienceType { Code = ExperienceTypeCodes.DIPLOMACY, DisplayName = "Diplomacy", IconPath = "", SortOrder = 10 });

        await context.SaveChangesAsync();
    }

    private async Task AddUnmetRelationshipsAsync(int firstPlayerId, int secondPlayerId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerRelationships.AddRange(
            new PlayerRelationship { GameId = GameId, PlayerId = firstPlayerId, OtherPlayerId = secondPlayerId },
            new PlayerRelationship { GameId = GameId, PlayerId = secondPlayerId, OtherPlayerId = firstPlayerId });

        await context.SaveChangesAsync();
    }

    private async Task<int> AddThirdPlayerAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var player = new Player
        {
            GameId = GameId,
            RulerTitle = Player.DEFAULT_RULER_TITLE,
            RulerName = "Faction 3",
            FactionName = "Faction 3",
            PeopleName = "People 3",
            Demonym = "Person 3",
            Language = "Language",
            RulerPortraitPath = Player.DEFAULT_RULER_PORTRAIT_PATH,
            Status = PlayerStatus.Active
        };

        context.Players.Add(player);
        await context.SaveChangesAsync();

        return player.Id;
    }

    private async Task AssertPendingPointsAsync(params (int PlayerId, int Points)[] expected)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var pending = await context.PendingExperienceAccruals.Select(a => new { a.PlayerId, a.Points }).ToListAsync();

        Assert.That(pending.Select(a => (a.PlayerId, a.Points)), Is.EquivalentTo(expected));
    }
}
