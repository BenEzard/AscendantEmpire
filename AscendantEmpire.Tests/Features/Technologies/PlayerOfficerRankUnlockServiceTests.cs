using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Technologies.Services;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Military;
using AscendantEmpire.Domain.Entities.Technologies;
using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Technologies;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AscendantEmpire.Tests.Features.Technologies;

/// <summary>
/// Tests for <see cref="PlayerOfficerRankUnlockService"/>: that a Player's rank levels unlock where their discovered technologies grant them, and stay unlocked.
/// </summary>
/// <remarks>
/// <para>
/// On the in-memory tier. The service is LINQ reads and tracked writes, with no raw SQL, bulk update or transaction.
/// </para>
/// <para>
/// It never saves, so every helper here commits on the service's behalf, the way a real caller does at the end of its own unit of work. The rank rows start
/// fully locked and unticked, so a test sees exactly what the service wrote.
/// </para>
/// </remarks>
[TestFixture]
internal class PlayerOfficerRankUnlockServiceTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _LADDER_LENGTH = 3;

    private readonly PlayerOfficerRankUnlockService _service = new(NullLogger<PlayerOfficerRankUnlockService>.Instance);

    private int _playerId;

    [SetUp]
    public async Task SeedPlayerAndRanksAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Player player = BuildPlayer("Tester");

        context.Players.Add(player);

        await context.SaveChangesAsync();

        _playerId = player.Id;

        foreach (DomainType domain in new[] { DomainType.Land, DomainType.Water })
        {
            for (int level = 1; level <= _LADDER_LENGTH; level++)
            {
                context.PlayerOfficerRanks.Add(new PlayerOfficerRank
                {
                    PlayerId = _playerId,
                    MovementDomain = domain,
                    Level = level,
                    Title = $"{domain} {level}",
                    InUse = false,
                    IsUnlocked = false
                });
            }
        }

        await context.SaveChangesAsync();
    }

    #region Unlocking

    [Test, Description("A level no discovered technology grants stays locked, which is the resting state the gate depends on.")]
    public async Task ShouldLeaveTheLevelLockedWhenNoDiscoveredTechnologyGrantsItAsync()
    {
        int technologyId = await AddTechnologyAsync("Stone.Warfare1");
        await AddGrantAsync(technologyId, DomainType.Land, 2);
        await SetStatusAsync(technologyId, TechnologyStatus.Discovered);

        await ReconcilePlayerAsync();

        PlayerOfficerRank land3 = await GetRankAsync(DomainType.Land, 3);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(land3.IsUnlocked, Is.False);
            Assert.That(land3.InUse, Is.False);
        }
    }

    [Test, Description("A discovered grant unlocks its own domain and level and no other, because naval knowledge should not raise a land ladder.")]
    public async Task ShouldUnlockOnlyTheGrantedDomainAndLevelWhenTheTechnologyIsDiscoveredAsync()
    {
        int technologyId = await AddTechnologyAsync("Stone.Seafaring1");
        await AddGrantAsync(technologyId, DomainType.Water, 2);
        await SetStatusAsync(technologyId, TechnologyStatus.Discovered);

        await ReconcilePlayerAsync();

        List<PlayerOfficerRank> ranks = await ListRanksAsync();

        List<(DomainType Domain, int Level)> unlocked = [.. ranks
            .Where(rank => rank.IsUnlocked)
            .Select(rank => (rank.MovementDomain, rank.Level))];

        Assert.That(unlocked, Is.EquivalentTo(new[] { (DomainType.Land, 1), (DomainType.Water, 1), (DomainType.Water, 2) }));
    }

    [Test, Description("A technology row added and discovered in the caller's unsaved work still unlocks its rank, since a query alone never returns it.")]
    public async Task ShouldUnlockTheLevelWhenTheDiscoveredRowIsNotSavedYetAsync()
    {
        int technologyId = await AddTechnologyAsync("Stone.Warfare1");
        await AddGrantAsync(technologyId, DomainType.Land, 2);

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.PlayerTechnologies.Add(new PlayerTechnology
            {
                PlayerId = _playerId,
                TechnologyId = technologyId,
                GameId = _GAME_ID,
                Status = TechnologyStatus.Discovered
            });

            await _service.ReconcileAsync(context, _GAME_ID, _playerId, CancellationToken.None);
            await context.SaveChangesAsync();
        }

        PlayerOfficerRank land2 = await GetRankAsync(DomainType.Land, 2);

        Assert.That(land2.IsUnlocked, Is.True);
    }

    [Test, Description("A grant on a technology the player has not discovered leaves the level locked, since the grant is the catalogue's offer rather than the player's entitlement.")]
    public async Task ShouldLeaveTheLevelLockedWhenTheGrantingTechnologyIsUndiscoveredAsync()
    {
        int technologyId = await AddTechnologyAsync("Stone.Warfare1");
        await AddGrantAsync(technologyId, DomainType.Land, 2);
        await SetStatusAsync(technologyId, TechnologyStatus.Available);

        await ReconcilePlayerAsync();

        PlayerOfficerRank land2 = await GetRankAsync(DomainType.Land, 2);

        Assert.That(land2.IsUnlocked, Is.False);
    }

    [Test, Description("The bottom level is unlocked with no grant at all, so the rule that a player can always field something needs no catalogue entry to hold.")]
    public async Task ShouldUnlockTheBottomLevelWhenNothingGrantsItAsync()
    {
        await ReconcilePlayerAsync();

        List<PlayerOfficerRank> bottomRanks = [.. (await ListRanksAsync()).Where(rank => rank.Level == 1)];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(bottomRanks, Has.Count.EqualTo(2));
            Assert.That(bottomRanks.Select(rank => rank.IsUnlocked), Is.All.True);
        }
    }

    [Test, Description("A game reconcile unlocks only the player who discovered the granting technology, so one player's research cannot raise another player's ladder.")]
    public async Task ShouldUnlockOnlyTheDiscoveringPlayerWhenReconcilingTheGameAsync()
    {
        int otherPlayerId = await AddSettledLandPlayerAsync();
        int technologyId = await AddTechnologyAsync("Stone.Warfare1");
        await AddGrantAsync(technologyId, DomainType.Land, 2);
        await SetStatusAsync(technologyId, TechnologyStatus.Discovered);

        int changed;

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            changed = await _service.ReconcileGameAsync(context, _GAME_ID, CancellationToken.None);

            await context.SaveChangesAsync();
        }

        List<PlayerOfficerRank> discovererRanks = await ListRanksAsync();
        List<PlayerOfficerRank> otherRanks = await ListRanksAsync(otherPlayerId);

        PlayerOfficerRank discovererLand2 = discovererRanks.Single(rank => rank.MovementDomain == DomainType.Land && rank.Level == 2);
        PlayerOfficerRank otherLand2 = otherRanks.Single(rank => rank.MovementDomain == DomainType.Land && rank.Level == 2);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(discovererLand2.IsUnlocked, Is.True);
            Assert.That(discovererLand2.InUse, Is.True);
            Assert.That(otherLand2.IsUnlocked, Is.False);
            Assert.That(otherLand2.InUse, Is.False);
            Assert.That(changed, Is.EqualTo(discovererRanks.Count(rank => rank.IsUnlocked)));
        }
    }

    #endregion

    #region InUse

    [Test, Description("Opening a lock also ticks the level into use, so the player's tier cap rises the turn they discover the technology instead of waiting on a checkbox.")]
    public async Task ShouldSetTheLevelInUseWhenItsLockFirstOpensAsync()
    {
        int technologyId = await AddTechnologyAsync("Stone.Warfare1");
        await AddGrantAsync(technologyId, DomainType.Land, 2);
        await SetStatusAsync(technologyId, TechnologyStatus.Discovered);

        await ReconcilePlayerAsync();

        PlayerOfficerRank land2 = await GetRankAsync(DomainType.Land, 2);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(land2.IsUnlocked, Is.True);
            Assert.That(land2.InUse, Is.True);
        }
    }

    [Test, Description("A level the player has deliberately unticked stays unticked through later reconciles, because a smaller formation trains faster and that choice is theirs to keep.")]
    public async Task ShouldLeaveTheUntickedLevelAloneWhenReconcilingAgainAsync()
    {
        int firstId = await AddTechnologyAsync("Stone.Warfare1");
        await AddGrantAsync(firstId, DomainType.Land, 2);
        await SetStatusAsync(firstId, TechnologyStatus.Discovered);

        await ReconcilePlayerAsync();
        await SetInUseAsync(DomainType.Land, 2, inUse: false);

        int secondId = await AddTechnologyAsync("Stone.Warfare2");
        await AddGrantAsync(secondId, DomainType.Land, 2);
        await SetStatusAsync(secondId, TechnologyStatus.Discovered);

        int changed = await ReconcilePlayerAsync();

        PlayerOfficerRank land2 = await GetRankAsync(DomainType.Land, 2);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(changed, Is.Zero);
            Assert.That(land2.IsUnlocked, Is.True);
            Assert.That(land2.InUse, Is.False);
        }
    }

    [Test, Description("Unlocking a level above an unticked one leaves it unticked, so the server cannot strand a player behind a gap in their own in-use ladder.")]
    public async Task ShouldLeaveTheNewLevelUntickedWhenALowerLevelIsNotInUseAsync()
    {
        int firstId = await AddTechnologyAsync("Stone.Warfare1");
        await AddGrantAsync(firstId, DomainType.Land, 2);
        await SetStatusAsync(firstId, TechnologyStatus.Discovered);

        await ReconcilePlayerAsync();
        await SetInUseAsync(DomainType.Land, 2, inUse: false);

        int secondId = await AddTechnologyAsync("Stone.Warfare2");
        await AddGrantAsync(secondId, DomainType.Land, 3);
        await SetStatusAsync(secondId, TechnologyStatus.Discovered);

        await ReconcilePlayerAsync();

        PlayerOfficerRank land1 = await GetRankAsync(DomainType.Land, 1);
        PlayerOfficerRank land2 = await GetRankAsync(DomainType.Land, 2);
        PlayerOfficerRank land3 = await GetRankAsync(DomainType.Land, 3);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(land3.IsUnlocked, Is.True);
            Assert.That(land3.InUse, Is.False);
            Assert.That(land2.IsUnlocked, Is.True);
            Assert.That(land2.InUse, Is.False);
            Assert.That(land1.IsUnlocked, Is.True);
            Assert.That(land1.InUse, Is.True);
        }
    }

    [Test, Description("Two consecutive levels granted together both tick into use even when the rows load highest first, so the lower level's tick is visible to the higher one's decision.")]
    public async Task ShouldTickBothLevelsWhenConsecutiveLevelsUnlockTogetherAsync()
    {
        _playerId = await AddLandPlayerWithRanksInsertedDescendingAsync();

        int technologyId = await AddTechnologyAsync("Stone.Warfare1");
        await AddGrantAsync(technologyId, DomainType.Land, 2);
        await AddGrantAsync(technologyId, DomainType.Land, 3);
        await SetStatusAsync(technologyId, TechnologyStatus.Discovered);

        await ReconcilePlayerAsync();

        PlayerOfficerRank land2 = await GetRankAsync(DomainType.Land, 2);
        PlayerOfficerRank land3 = await GetRankAsync(DomainType.Land, 3);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(land2.IsUnlocked, Is.True);
            Assert.That(land2.InUse, Is.True);
            Assert.That(land3.IsUnlocked, Is.True);
            Assert.That(land3.InUse, Is.True);
        }
    }

    [Test, Description("A gap in the Land ladder does not stop a Water level ticking, because the in-use run is per domain and a cross-domain check would strand naval levels.")]
    public async Task ShouldTickTheWaterLevelWhenOnlyTheLandLadderHasAGapAsync()
    {
        int landTechnologyId = await AddTechnologyAsync("Stone.Warfare1");
        await AddGrantAsync(landTechnologyId, DomainType.Land, 2);
        await SetStatusAsync(landTechnologyId, TechnologyStatus.Discovered);

        await ReconcilePlayerAsync();
        await SetInUseAsync(DomainType.Land, 2, inUse: false);

        int waterTechnologyId = await AddTechnologyAsync("Stone.Seafaring1");
        await AddGrantAsync(waterTechnologyId, DomainType.Water, 2);
        await AddGrantAsync(waterTechnologyId, DomainType.Water, 3);
        await SetStatusAsync(waterTechnologyId, TechnologyStatus.Discovered);

        await ReconcilePlayerAsync();

        PlayerOfficerRank water3 = await GetRankAsync(DomainType.Water, 3);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(water3.IsUnlocked, Is.True);
            Assert.That(water3.InUse, Is.True);
        }
    }

    [Test, Description("A level opened above a still-locked one stays unticked, so the in-use run cannot jump a level the player has not earned.")]
    public async Task ShouldLeaveTheNewLevelUntickedWhenALowerLevelIsStillLockedAsync()
    {
        int technologyId = await AddTechnologyAsync("Stone.Warfare2");
        await AddGrantAsync(technologyId, DomainType.Land, 3);
        await SetStatusAsync(technologyId, TechnologyStatus.Discovered);

        await ReconcilePlayerAsync();

        PlayerOfficerRank land2 = await GetRankAsync(DomainType.Land, 2);
        PlayerOfficerRank land3 = await GetRankAsync(DomainType.Land, 3);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(land2.IsUnlocked, Is.False);
            Assert.That(land3.IsUnlocked, Is.True);
            Assert.That(land3.InUse, Is.False);
        }
    }

    #endregion

    #region Convergence

    [Test, Description("A second reconcile over settled state changes nothing, which is what lets the end-turn pipeline call it on every discovery without consequence.")]
    public async Task ShouldChangeNothingWhenReconcilingTwiceAsync()
    {
        int technologyId = await AddTechnologyAsync("Stone.Warfare1");
        await AddGrantAsync(technologyId, DomainType.Land, 2);
        await SetStatusAsync(technologyId, TechnologyStatus.Discovered);

        int first = await ReconcilePlayerAsync();
        int second = await ReconcilePlayerAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(first, Is.GreaterThan(0));
            Assert.That(second, Is.Zero);
        }
    }

    [Test, Description("A level stays unlocked once earned even if its grant leaves the catalogue, because an unlock is permanent and only the catalogue could ever have withdrawn it.")]
    public async Task ShouldKeepTheLevelUnlockedWhenItsGrantIsNoLongerAuthoredAsync()
    {
        int technologyId = await AddTechnologyAsync("Stone.Warfare1");
        await AddGrantAsync(technologyId, DomainType.Land, 2);
        await SetStatusAsync(technologyId, TechnologyStatus.Discovered);

        await ReconcilePlayerAsync();
        await RemoveGrantsAsync(technologyId);

        Assert.That(await CountGrantsAsync(), Is.Zero);

        int changed = await ReconcilePlayerAsync();

        PlayerOfficerRank land2 = await GetRankAsync(DomainType.Land, 2);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(changed, Is.Zero);
            Assert.That(land2.IsUnlocked, Is.True);
            Assert.That(land2.InUse, Is.True);
        }
    }

    #endregion

    #region Helpers

    private static Player BuildPlayer(string rulerName)
    {
        return new Player
        {
            GameId = _GAME_ID,
            RulerTitle = Player.DEFAULT_RULER_TITLE,
            RulerName = rulerName,
            FactionName = $"{rulerName}s",
            PeopleName = $"{rulerName} People",
            Demonym = $"{rulerName}ian",
            Language = $"{rulerName}ish",
            RulerPortraitPath = "/portraits/01_western_king.png",
            Status = PlayerStatus.Active
        };
    }

    private async Task<int> AddTechnologyAsync(string code)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var technology = new Technology
        {
            Code = code,
            DisplayName = code,
            IconPath = string.Empty,
            Era = TechnologyEra.Stone,
            SortOrder = await context.Technologies.CountAsync() + 1,
            DirectedRequired = 100
        };

        context.Technologies.Add(technology);
        await context.SaveChangesAsync();

        return technology.Id;
    }

    private async Task AddGrantAsync(int technologyId, DomainType domain, int level)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.TechnologyOfficerRankGrants.Add(new TechnologyOfficerRankGrant
        {
            TechnologyId = technologyId,
            MovementDomain = domain,
            Level = level
        });

        await context.SaveChangesAsync();
    }

    private async Task RemoveGrantsAsync(int technologyId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.TechnologyOfficerRankGrants.RemoveRange(context.TechnologyOfficerRankGrants.Where(grant => grant.TechnologyId == technologyId));

        await context.SaveChangesAsync();
    }

    private async Task<int> CountGrantsAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.TechnologyOfficerRankGrants.CountAsync();
    }

    /// <summary>
    /// Adds a Player whose locked Land rows are inserted highest level first, so the service loads them in descending order.
    /// </summary>
    /// <remarks>
    /// A fresh Player rather than a reseed of the fixture's own, because the in-memory store reuses the slots of deleted rows and would hand a reseed back in
    /// ascending order.
    /// </remarks>
    private async Task<int> AddLandPlayerWithRanksInsertedDescendingAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Player player = BuildPlayer("Descender");

        context.Players.Add(player);

        await context.SaveChangesAsync();

        for (int level = _LADDER_LENGTH; level >= 1; level--)
        {
            context.PlayerOfficerRanks.Add(new PlayerOfficerRank
            {
                PlayerId = player.Id,
                MovementDomain = DomainType.Land,
                Level = level,
                Title = $"Land {level}",
                InUse = false,
                IsUnlocked = false
            });

            await context.SaveChangesAsync();
        }

        return player.Id;
    }

    private async Task SetStatusAsync(int technologyId, TechnologyStatus status)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerTechnologies.Add(new PlayerTechnology
        {
            PlayerId = _playerId,
            TechnologyId = technologyId,
            GameId = _GAME_ID,
            Status = status,
            DirectedRequired = 100,
            DirectedPoints = 0,
            ExperiencePoints = 0,
            DiffusionPoints = 0
        });

        await context.SaveChangesAsync();
    }

    private async Task SetInUseAsync(DomainType domain, int level, bool inUse)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        PlayerOfficerRank rank = await context.PlayerOfficerRanks
            .SingleAsync(row => row.PlayerId == _playerId && row.MovementDomain == domain && row.Level == level);

        rank.InUse = inUse;

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Reconciles the Player and commits, since the service joins its caller's unit of work and never saves.
    /// </summary>
    private async Task<int> ReconcilePlayerAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int changed = await _service.ReconcileAsync(context, _GAME_ID, _playerId, CancellationToken.None);

        await context.SaveChangesAsync();

        return changed;
    }

    private async Task<List<PlayerOfficerRank>> ListRanksAsync()
    {
        return await ListRanksAsync(_playerId);
    }

    private async Task<List<PlayerOfficerRank>> ListRanksAsync(int playerId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.PlayerOfficerRanks
            .AsNoTracking()
            .Where(rank => rank.PlayerId == playerId)
            .ToListAsync();
    }

    /// <summary>
    /// Adds a second Player in the same Game whose Land ladder is already settled, so a reconcile writes nothing to it unless the slicing leaks.
    /// </summary>
    private async Task<int> AddSettledLandPlayerAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Player player = BuildPlayer("Rival");

        context.Players.Add(player);

        await context.SaveChangesAsync();

        for (int level = 1; level <= _LADDER_LENGTH; level++)
        {
            context.PlayerOfficerRanks.Add(new PlayerOfficerRank
            {
                PlayerId = player.Id,
                MovementDomain = DomainType.Land,
                Level = level,
                Title = $"Land {level}",
                InUse = level == 1,
                IsUnlocked = level == 1
            });
        }

        await context.SaveChangesAsync();

        return player.Id;
    }

    private async Task<PlayerOfficerRank> GetRankAsync(DomainType domain, int level)
    {
        List<PlayerOfficerRank> ranks = await ListRanksAsync();

        return ranks.Single(rank => rank.MovementDomain == domain && rank.Level == level);
    }

    #endregion
}
