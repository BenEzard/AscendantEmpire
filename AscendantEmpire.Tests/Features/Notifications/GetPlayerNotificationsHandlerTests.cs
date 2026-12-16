using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Notifications.Handlers;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.BackendContracts.Notifications.GetPlayerNotifications;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Entities.Technologies;
using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.Domain.Enums.Notifications;
using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.Domain.Enums.Technologies;
using AscendantEmpire.Domain.Enums.Turns;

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
            _campaignTurnService);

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

    [Test, Description("Nothing writes a tile yet, so a technology notification offers the client no coordinates to pan to.")]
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

    [Test, Description("An abandoned construction reads with the settlement's own name, under domestic management, so the player knows which site was left.")]
    public async Task ShouldNameTheSettlementWhenItsConstructionWasAbandonedAsync()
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
                Population = 0,
                FoundedOnRoundNumber = 1,
                FoundedOnTurnId = 1
            });

            context.PlayerNotifications.Add(new PlayerNotification
            {
                GameId = _GAME_ID,
                PlayerId = _playerId,
                RoundNumber = _CURRENT_ROUND_NUMBER - 1,
                NotificationType = PlayerNotificationType.SettlementConstructionAbandoned,
                SubjectType = PlayerNotificationSubjectType.Settlement,
                SubjectId = 30
            });

            await context.SaveChangesAsync();
        }

        PlayerNotificationItem notification = (await ReadAsync(_playerId)).Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(notification.Message, Is.EqualTo("The founding of settlement 'Riverhold' has been abandoned."));
            Assert.That(notification.Category, Is.EqualTo(InformationCategory.DomesticManagement));
        }
    }

    #region Helpers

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
