using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Notifications;
using AscendantEmpire.Tests.Features.Maps.MapResources;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Tests.Features.Notifications;

/// <summary>
/// Tests that the database enforces the one rule on <c>game.PlayerNotification</c>: one row per Player, Round, type, subject and tile.
/// </summary>
/// <remarks>
/// Containerised because a filtered unique index is the thing under test, which <c>testing.md</c> says the in-memory provider cannot reproduce. The per-test
/// database is restored from the migrated template, so this also proves the migration created the index.
/// </remarks>
[TestFixture]
internal class PlayerNotificationConstraintTests : SqlServerTestBase
{
    private const int _ROUND_NUMBER = 4;
    private const int _SUBJECT_ID = 77;

    private int _gameId;
    private int _playerId;

    [SetUp]
    public async Task SeedGameAndPlayerAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var game = new GameIndex
        {
            CampaignMapIndexId = 1,
            GameName = "Notification Game",
            NumberOfPlayers = 2,
            CreationStatus = GameCreationStatus.SetupComplete,
            PlayStatus = GamePlayStatus.InProgress,
            CreatedAt = DateTimeOffset.UtcNow,
            GenerationSeed = 1,
            BattleMapSize = TestGameSettings.MINIMUM_BATTLE_MAP_SIZE,
            MapWidth = 10,
            MapHeight = 10,
            CampaignMapOffsetId = 0,
        };

        context.GameIndex.Add(game);
        await context.SaveChangesAsync();

        var player = new Player
        {
            GameId = game.Id,
            RulerTitle = Player.DEFAULT_RULER_TITLE,
            RulerName = "Ruler",
            FactionName = "Faction",
            PeopleName = "People",
            Demonym = "Person",
            Language = "Language",
            RulerPortraitPath = "/portraits/01_western_king.png",
            Status = PlayerStatus.Active,
            CampaignOffsetId = 1,
        };

        context.Players.Add(player);
        await context.SaveChangesAsync();

        _gameId = game.Id;
        _playerId = player.Id;
    }

    [Test, Description("A second row for the same Player, Round, type and subject is refused, so a re-run of the end-of-Turn step cannot list one technology twice.")]
    public async Task ShouldRefuseDuplicateWhenSameRoundTypeAndSubjectAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerNotifications.Add(BuildNotification(PlayerNotificationType.TechnologiesAvailable, _SUBJECT_ID));
        await context.SaveChangesAsync();

        context.PlayerNotifications.Add(BuildNotification(PlayerNotificationType.TechnologiesAvailable, _SUBJECT_ID));

        Assert.That(async () => await context.SaveChangesAsync(), Throws.InstanceOf<DbUpdateException>());
    }

    [Test, Description("Two rows of one type in one Round are allowed when their subjects differ, which is what lets several technologies fold into one line.")]
    public async Task ShouldAllowTwoRowsWhenSubjectsDifferAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerNotifications.AddRange(
            BuildNotification(PlayerNotificationType.TechnologiesAvailable, _SUBJECT_ID),
            BuildNotification(PlayerNotificationType.TechnologiesAvailable, _SUBJECT_ID + 1));

        await context.SaveChangesAsync();

        Assert.That(await context.PlayerNotifications.CountAsync(row => row.PlayerId == _playerId), Is.EqualTo(2));
    }

    [Test, Description("One subject may be both discovered and newly available in a Round, because the two types are different news about it.")]
    public async Task ShouldAllowTwoRowsWhenTypesDifferAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerNotifications.AddRange(
            BuildNotification(PlayerNotificationType.TechnologiesAvailable, _SUBJECT_ID),
            BuildNotification(PlayerNotificationType.TechnologyDiscovered, _SUBJECT_ID));

        await context.SaveChangesAsync();

        Assert.That(await context.PlayerNotifications.CountAsync(row => row.PlayerId == _playerId), Is.EqualTo(2));
    }

    [Test, Description("Two rows sharing a subject id are allowed when their subject kinds differ, because an id only means anything within its own catalogue.")]
    public async Task ShouldAllowTwoRowsWhenSubjectTypesDifferAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        PlayerNotification otherCatalogue = BuildNotification(PlayerNotificationType.TechnologiesAvailable, _SUBJECT_ID);
        otherCatalogue.SubjectType = (PlayerNotificationSubjectType)99;

        context.PlayerNotifications.AddRange(BuildNotification(PlayerNotificationType.TechnologiesAvailable, _SUBJECT_ID), otherCatalogue);

        await context.SaveChangesAsync();

        Assert.That(await context.PlayerNotifications.CountAsync(row => row.PlayerId == _playerId), Is.EqualTo(2));
    }

    [Test, Description("One type can be found on two tiles in one Round, but only once on each.")]
    public async Task ShouldAllowOneFindPerTileAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        await MapResourceTestSeed.EnsureBiomeAsync(context, BiomeType.Forest);
        await MapResourceTestSeed.EnsureGeographyAsync(context, CampaignMapGeographyType.Flat);

        CampaignMap[] tiles = [BuildTile(xCoord: 0), BuildTile(xCoord: 1)];
        context.CampaignMaps.AddRange(tiles);
        await context.SaveChangesAsync();

        context.PlayerNotifications.AddRange(tiles.Select(tile => BuildFind(tile.CampaignMapId)));
        await context.SaveChangesAsync();

        context.PlayerNotifications.Add(BuildFind(tiles[0].CampaignMapId));

        Assert.That(async () => await context.SaveChangesAsync(), Throws.InstanceOf<DbUpdateException>());
    }

    private CampaignMap BuildTile(int xCoord)
    {
        return new CampaignMap
        {
            GameId = _gameId,
            CampaignMapId = xCoord + 1,
            XCoord = xCoord,
            YCoord = 0,
            BiomeTypeId = BiomeType.Forest,
            CampaignMapGeographyTypeId = CampaignMapGeographyType.Flat,
            Biome = null!,
            Geography = null!,
            Game = null!,
            FirstVisitor = null,
            LastVisitor = null,
            OwnedBy = null
        };
    }

    private PlayerNotification BuildFind(int tileId)
    {
        PlayerNotification find = BuildNotification(PlayerNotificationType.MapResourceFound, _SUBJECT_ID);
        find.SubjectType = PlayerNotificationSubjectType.MapResourceType;
        find.CampaignMapTileId = tileId;

        return find;
    }

    private PlayerNotification BuildNotification(PlayerNotificationType notificationType, int subjectId)
    {
        return new PlayerNotification
        {
            GameId = _gameId,
            PlayerId = _playerId,
            RoundNumber = _ROUND_NUMBER,
            NotificationType = notificationType,
            SubjectType = PlayerNotificationSubjectType.Technology,
            SubjectId = subjectId
        };
    }
}
