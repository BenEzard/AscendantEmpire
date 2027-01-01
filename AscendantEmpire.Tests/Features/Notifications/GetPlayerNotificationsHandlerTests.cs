using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Notifications.Handlers;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.BackendContracts.Notifications.GetPlayerNotifications;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Maps.MapResources;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Entities.Technologies;
using AscendantEmpire.Domain.Entities.Turns;
using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.Domain.Enums.Notifications;
using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.Domain.Enums.Technologies;
using AscendantEmpire.Domain.Enums.Turns;
using AscendantEmpire.Tests.Features.Maps.CampaignMaps;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Notifications;

/// <summary>
/// Tests the read side of the Notifications digest: which Round's rows a Player is given, and who is answered at all.
/// </summary>
/// <remarks>
/// In-memory. The handler is ordinary LINQ reads over the change tracker, and the Round comes from a substituted
/// <see cref="ICampaignTurnService"/> rather than from a Turn Queue, so nothing here needs a relational engine. The composition itself is pinned without a
/// database in <see cref="PlayerNotificationComposerTests"/>; what is tested here is the window and the refusals.
/// </remarks>
[TestFixture]
internal class GetPlayerNotificationsHandlerTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _CURRENT_ROUND_NUMBER = 4;
    private const int _POTTERY_ID = 1;

    private readonly SightTerrainGrid _grid = new(new CampaignMapGeometry(CampaignMapOffsetId: 100, Width: 20, Height: 8, WrapsHorizontally: false, WrapsVertically: false));

    private ICampaignTurnService _campaignTurnService = null!;
    private GetPlayerNotificationsHandler _handler = null!;
    private int _playerId;
    private int _otherPlayerId;

    [SetUp]
    public async Task SeedGameAndPlayersAsync()
    {
        _campaignTurnService = Substitute.For<ICampaignTurnService>();
        SetCurrentRound(_CURRENT_ROUND_NUMBER);

        _handler = new GetPlayerNotificationsHandler(
            NullLogger<GetPlayerNotificationsHandler>.Instance,
            DbFactory,
            _campaignTurnService,
            new FakeSightDataReader(_grid));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.GameIndex.Add(new GameIndex
        {
            Id = _GAME_ID,
            GameName = "Fixture",
            CampaignMapIndexId = 1,
            NumberOfPlayers = 2,
            CreationStatus = GameCreationStatus.SetupComplete,
            PlayStatus = GamePlayStatus.InProgress,
            CreatedAt = DateTimeOffset.UtcNow,
            GenerationSeed = 1,
            BattleMapSize = 30
        });

        var player = BuildPlayer("First");
        var other = BuildPlayer("Second");

        context.Players.AddRange(player, other);

        context.Technologies.Add(new Technology
        {
            Id = _POTTERY_ID,
            Code = "Pottery",
            DisplayName = "Pottery",
            IconPath = "/technology/pottery.png",
            Era = TechnologyEra.Stone,
            SortOrder = 1
        });

        await context.SaveChangesAsync();

        _playerId = player.Id;
        _otherPlayerId = other.Id;
    }

    [Test, Description("Only the Round that just closed is returned, because the panel is a digest of what changed rather than a log.")]
    public async Task ShouldReturnPreviousRoundOnlyWhenRoundsHaveRowsEitherSideAsync()
    {
        await AddNotificationAsync(_playerId, _CURRENT_ROUND_NUMBER - 2, PlayerNotificationType.TechnologyDiscovered);
        await AddNotificationAsync(_playerId, _CURRENT_ROUND_NUMBER - 1, PlayerNotificationType.TechnologiesAvailable);
        await AddNotificationAsync(_playerId, _CURRENT_ROUND_NUMBER, PlayerNotificationType.TechnologyDiscovered);

        IReadOnlyCollection<PlayerNotificationItem> notifications = await ReadAsync(_playerId);

        Assert.That(
            notifications.Select(notification => notification.NotificationType),
            Is.EqualTo(new[] { PlayerNotificationType.TechnologiesAvailable }));
    }

    [Test, Description("Round one returns nothing, since there is no previous Round to report on.")]
    public async Task ShouldReturnNothingWhenCurrentRoundIsOneAsync()
    {
        SetCurrentRound(1);
        await AddNotificationAsync(_playerId, roundNumber: 1, PlayerNotificationType.TechnologyDiscovered);

        Assert.That(await ReadAsync(_playerId), Is.Empty);
    }

    [Test, Description("A quiet previous Round returns an empty digest rather than failing, so the panel behaves exactly as it does today.")]
    public async Task ShouldReturnEmptyWhenPreviousRoundHasNoRowsAsync()
    {
        Assert.That(await ReadAsync(_playerId), Is.Empty);
    }

    [Test, Description("Another Player's rows are never returned, because the digest is addressed to one Player.")]
    public async Task ShouldExcludeRowsWhenAddressedToAnotherPlayerAsync()
    {
        await AddNotificationAsync(_otherPlayerId, _CURRENT_ROUND_NUMBER - 1, PlayerNotificationType.TechnologyDiscovered);

        Assert.That(await ReadAsync(_playerId), Is.Empty);
    }

    [Test, Description("A Player who is not in the Game is told so rather than answered with an empty digest, which would read as a quiet Round.")]
    public async Task ShouldRefuseWhenPlayerIsNotInTheGameAsync()
    {
        ServiceResult<IReadOnlyCollection<PlayerNotificationItem>> result = await _handler.Handle(new GetPlayerNotificationsRequest(_GAME_ID, _playerId + 500), CancellationToken.None);

        Assert.That(result.HasSucceeded, Is.False);
    }

    [Test, Description("A Game with no live Campaign lane keeps the Round lookup's own NotFound, so it is not flattened into a plain failure that would hide two live lanes.")]
    public async Task ShouldPassOnRoundLookupStatusWhenGameHasNoLiveLaneAsync()
    {
        _campaignTurnService
            .GetCurrentRoundNumberAsync(Arg.Any<AscendantEmpireContext>(), _GAME_ID, Arg.Any<CancellationToken>())
            .Returns(ServiceResult<int>.NotFound("No active campaign turn queue."));

        ServiceResult<IReadOnlyCollection<PlayerNotificationItem>> result = await _handler.Handle(new GetPlayerNotificationsRequest(_GAME_ID, _playerId), CancellationToken.None);

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
    }

    [Test, Description("A notification about no place, such as a technology's, offers the client no coordinates to pan to.")]
    public async Task ShouldReturnNoCoordinatesWhenRowHasNoTileAsync()
    {
        await AddNotificationAsync(_playerId, _CURRENT_ROUND_NUMBER - 1, PlayerNotificationType.TechnologyDiscovered);

        PlayerNotificationItem notification = (await ReadAsync(_playerId)).Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(notification.XCoord, Is.Null);
            Assert.That(notification.YCoord, Is.Null);
        }
    }

    [TestCase(
        PlayerNotificationType.SettlementConstructionAbandoned,
        "The founding of settlement 'Riverhold' has been abandoned.",
        Description = "An abandoned construction reads with the settlement's own name, under domestic management, so the player knows which site was left.")]
    [TestCase(
        PlayerNotificationType.GoldenAgeBegun,
        "A golden age has begun: word of 'Riverhold' is spreading, and newcomers are on their way while it is well fed. More children will be born in all your settlements.",
        Description = "A golden age names the village people are joining, under domestic management, so the player knows which one to keep fed.")]
    public async Task ShouldNameTheSettlementWhenTheNewsIsAboutOneAsync(PlayerNotificationType notificationType, string expectedMessage)
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.Settlements.Add(new Settlement
            {
                Id = 30,
                GameId = _GAME_ID,
                StructureInstanceId = 1,
                FoundingPlayerId = _playerId,
                Name = "Riverhold",
                Tier = SettlementTier.Village,
                FoundedOnRoundNumber = 1,
                FoundedOnTurnId = 1
            });

            context.PlayerNotifications.Add(new PlayerNotification
            {
                GameId = _GAME_ID,
                PlayerId = _playerId,
                RoundNumber = _CURRENT_ROUND_NUMBER - 1,
                NotificationType = notificationType,
                SubjectType = PlayerNotificationSubjectType.Settlement,
                SubjectId = 30
            });

            await context.SaveChangesAsync();
        }

        PlayerNotificationItem notification = (await ReadAsync(_playerId)).Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(notification.Message, Is.EqualTo(expectedMessage));
            Assert.That(notification.Category, Is.EqualTo(InformationCategory.DomesticManagement));
        }
    }

    [TestCase(4, true, true, 5, "near Nearer", Description = "The nearest wins.")]
    [TestCase(4, false, true, 5, "near Farther", Description = "Another Player's is passed over, and five tiles is still near.")]
    [TestCase(4, true, false, 5, "near Farther", Description = "One without a name is passed over.")]
    [TestCase(4, false, true, 6, "at (5, 4)", Description = "Six tiles is too far, so the coordinates are shown.")]
    public async Task ShouldPlaceAFindByTheNearestOwnSettlementAsync(int nearerDistance, bool isNearerOwn, bool isNearerNamed, int fartherDistance, string expectedPlace)
    {
        const int x = 5;
        const int y = 4;

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            var type = new MapResourceType { Code = "TestType", DisplayName = "Test Type", MapResourceCategoryId = 1 };

            context.MapResourceTypes.Add(type);
            context.Settlements.AddRange(
                BuildSettlement("Farther", _playerId, _grid.IdOf(x + fartherDistance, y)),
                BuildSettlement(isNearerNamed ? "Nearer" : null, isNearerOwn ? _playerId : _otherPlayerId, _grid.IdOf(x + nearerDistance, y)));
            await context.SaveChangesAsync();

            context.PlayerNotifications.Add(new PlayerNotification
            {
                GameId = _GAME_ID,
                PlayerId = _playerId,
                RoundNumber = _CURRENT_ROUND_NUMBER - 1,
                NotificationType = PlayerNotificationType.MapResourceFound,
                SubjectType = PlayerNotificationSubjectType.MapResourceType,
                SubjectId = type.Id,
                CampaignMapTileId = _grid.IdOf(x, y)
            });
            await context.SaveChangesAsync();
        }

        PlayerNotificationItem notification = (await ReadAsync(_playerId)).Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(notification.Message, Is.EqualTo($"Test Type found {expectedPlace}"));
            Assert.That((notification.XCoord, notification.YCoord), Is.EqualTo((x, y)));
        }
    }

    [TestCase(1, Description = "Holds in a Game's first Round too, which has no closed Round behind it to report on.")]
    [TestCase(_CURRENT_ROUND_NUMBER, Description = "A Player who plays after whoever met them hears of it on their Turn that same Round, not a Round late.")]
    public async Task ShouldReportFirstContactInTheSameRoundWhenThePlayerHasNotYetPlayedAsync(int contactRound)
    {
        SetCurrentRound(contactRound);
        await AddTurnsAsync(contactRound, _otherPlayerId);
        await AddFirstContactAsync(contactRound);

        PlayerNotificationItem notification = (await ReadAsync(_playerId)).Single();

        Assert.That(notification.SubjectPlayerId, Is.EqualTo(_otherPlayerId));
    }

    [Test, Description("First contact stays in the digest while the Player takes the Turn it was raised for, so reading it again does not lose it.")]
    public async Task ShouldKeepReportingFirstContactWhenThePlayersTurnHasOpenedAsync()
    {
        await AddTurnsAsync(_CURRENT_ROUND_NUMBER, _otherPlayerId, _playerId);
        await AddFirstContactAsync(_CURRENT_ROUND_NUMBER);

        Assert.That(await ReadAsync(_playerId), Has.Count.EqualTo(1));
    }

    [Test, Description("A first contact already reported in its own Round is not repeated in the next, because the Player has had a Turn to read it.")]
    public async Task ShouldNotRepeatFirstContactWhenThePlayerPlayedAfterItAsync()
    {
        await AddTurnsAsync(_CURRENT_ROUND_NUMBER - 1, _otherPlayerId, _playerId);
        await AddFirstContactAsync(_CURRENT_ROUND_NUMBER - 1);

        Assert.That(await ReadAsync(_playerId), Is.Empty);
    }

    [Test, Description("A Player who had already played when they were met is not told until the next Round, which is when their next Turn comes.")]
    public async Task ShouldHoldFirstContactBackWhenThePlayerHasAlreadyPlayedAsync()
    {
        await AddTurnsAsync(_CURRENT_ROUND_NUMBER, _playerId, _otherPlayerId);
        await AddFirstContactAsync(_CURRENT_ROUND_NUMBER);

        Assert.That(await ReadAsync(_playerId), Is.Empty);
    }

    [Test, Description("A first contact made after the Player's Turn is reported in the next Round, so it is never missed altogether.")]
    public async Task ShouldReportFirstContactInTheNextRoundWhenThePlayerHadAlreadyPlayedAsync()
    {
        await AddTurnsAsync(_CURRENT_ROUND_NUMBER - 1, _playerId, _otherPlayerId);
        await AddFirstContactAsync(_CURRENT_ROUND_NUMBER - 1);

        Assert.That(await ReadAsync(_playerId), Has.Count.EqualTo(1));
    }

    #region Helpers

    /// <summary>
    /// Opens a Turn in the Round for each Player, in the order given.
    /// </summary>
    private async Task AddTurnsAsync(int roundNumber, params int[] playerIdsInTurnOrder)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var turnQueue = new TurnQueue { GameId = _GAME_ID, QueueType = TurnQueueType.Campaign, CurrentRoundNumber = roundNumber };
        context.TurnQueues.Add(turnQueue);

        foreach (int playerId in playerIdsInTurnOrder)
        {
            context.PlayerTurns.Add(new PlayerTurn { TurnQueue = turnQueue, PlayerId = playerId, RoundNumber = roundNumber, StartedAt = DateTimeOffset.UtcNow });

            await context.SaveChangesAsync();
        }
    }

    /// <summary>
    /// The other Player introduces themselves to the Player whose digest is read.
    /// </summary>
    private async Task AddFirstContactAsync(int roundNumber)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerNotifications.Add(new PlayerNotification
        {
            GameId = _GAME_ID,
            PlayerId = _playerId,
            RoundNumber = roundNumber,
            NotificationType = PlayerNotificationType.FirstContact,
            SubjectType = PlayerNotificationSubjectType.Player,
            SubjectId = _otherPlayerId
        });

        await context.SaveChangesAsync();
    }

    private void SetCurrentRound(int roundNumber)
    {
        _campaignTurnService
            .GetCurrentRoundNumberAsync(Arg.Any<AscendantEmpireContext>(), _GAME_ID, Arg.Any<CancellationToken>())
            .Returns(ServiceResult<int>.Succeed(roundNumber));
    }

    private async Task<IReadOnlyCollection<PlayerNotificationItem>> ReadAsync(int playerId)
    {
        ServiceResult<IReadOnlyCollection<PlayerNotificationItem>> result =
            await _handler.Handle(new GetPlayerNotificationsRequest(_GAME_ID, playerId), CancellationToken.None);

        Assert.That(result.HasSucceeded, Is.True, string.Join("; ", result.Errors));

        return result.SuccessValue!;
    }

    private async Task AddNotificationAsync(int playerId, int roundNumber, PlayerNotificationType notificationType)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerNotifications.Add(new PlayerNotification
        {
            GameId = _GAME_ID,
            PlayerId = playerId,
            RoundNumber = roundNumber,
            NotificationType = notificationType,
            SubjectType = PlayerNotificationSubjectType.Technology,
            SubjectId = _POTTERY_ID
        });

        await context.SaveChangesAsync();
    }

    private async Task RenameTechnologyAsync(string displayName)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Technology technology = await context.Technologies.FindAsync(_POTTERY_ID) ?? throw new InvalidOperationException("The fixture's technology is missing.");
        technology.DisplayName = displayName;

        await context.SaveChangesAsync();
    }

    private static Settlement BuildSettlement(string? name, int ownerPlayerId, int tileId)
    {
        return new Settlement
        {
            GameId = _GAME_ID,
            FoundingPlayerId = ownerPlayerId,
            Name = name,
            StructureInstance = new StructureInstance { GameId = _GAME_ID, CampaignMapTileId = tileId, OwnedByPlayerId = ownerPlayerId, CompletedOnTurnId = 1 }
        };
    }

    private static Player BuildPlayer(string name)
    {
        return new Player
        {
            GameId = _GAME_ID,
            RulerTitle = "Chief",
            RulerName = name,
            FactionName = name,
            PeopleName = "People",
            Demonym = "Person",
            Language = "Language",
            RulerPortraitPath = "/portraits/01_western_king.png"
        };
    }

    #endregion
}
