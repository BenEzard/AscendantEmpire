using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Military;
using AscendantEmpire.Application.Features.Military.Handlers;
using AscendantEmpire.BackendContracts.Military.GetOfficerRanks;
using AscendantEmpire.BackendContracts.Military.GetOrganisationStructure;
using AscendantEmpire.BackendContracts.Military.GetOrganisationTags;
using AscendantEmpire.BackendContracts.Military.SaveOfficerRanks;
using AscendantEmpire.BackendContracts.Military.SaveOrganisationStructure;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Military;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.UnitDesigns;

using Microsoft.Extensions.Logging.Abstractions;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Handlers.Military;

/// <summary>
/// Integration tests for the per-player military organisation handlers: officer rank ladders and organisation structures.
/// </summary>
/// <remarks>
/// These handlers stick to plain EF LINQ, <c>Add</c>/<c>Remove</c> and <c>SaveChanges</c>, and enforce their rules (duplicate ranks, tier caps) in code
/// rather than leaning on database constraints — so the in-memory tier suffices.
/// </remarks>
internal class MilitaryHandlersTests : InMemoryTestBase
{
    private int _playerId;

    #region Helpers

    /// <summary>Seeds a game and a single player, capturing the player id in <see cref="_playerId"/>.</summary>
    private async Task SeedGameAndPlayerAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var game = new GameIndex
        {
            GameName = "Test Game",
            CampaignMapIndexId = 0,
            NumberOfPlayers = 1,
            CreationStatus = GameCreationStatus.SetupInProgress,
            PlayStatus = GamePlayStatus.SetupInProgress,
            CreatedAt = DateTimeOffset.UtcNow,
            GenerationSeed = 0,
            BattleMapSize = 50,
        };
        context.GameIndex.Add(game);
        await context.SaveChangesAsync();

        var player = new Player
        {
            GameId = game.Id,
            RulerTitle = "King",
            RulerName = "Tester",
            FactionName = "Testers",
            PeopleName = "People",
            Demonym = "Person",
            Language = "Language",
            RulerPortraitPath = "/portraits/01_western_king.png",
            Status = PlayerStatus.Active,
        };
        context.Players.Add(player);
        await context.SaveChangesAsync();

        _playerId = player.Id;
    }

    /// <summary>Adds a tag of the given type and returns its id.</summary>
    private async Task<int> SeedTagAsync(string code, string displayName, TagType tagType)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        var tag = new Tag { Code = code, DisplayName = displayName, TagType = tagType };
        context.Tags.Add(tag);
        await context.SaveChangesAsync();
        return tag.Id;
    }

    /// <summary>Adds a MilitaryOrganisationalGroup tag with a movement domain and returns its id.</summary>
    private async Task<int> SeedOrgTagWithDomainAsync(string code, string displayName, DomainType domain)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        var tag = new Tag
        {
            Code = code,
            DisplayName = displayName,
            TagType = TagType.MilitaryOrganisationalGroup,
            MovementDomain = domain,
        };
        context.Tags.Add(tag);
        await context.SaveChangesAsync();
        return tag.Id;
    }

    /// <summary>Persists a reduced rank ladder for the player in a domain: <paramref name="inUseCount"/> levels, all unlocked and in use.</summary>
    private async Task SeedPlayerRanksAsync(DomainType domain, int inUseCount)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        for (int level = 1; level <= inUseCount; level++)
        {
            context.PlayerOfficerRanks.Add(new PlayerOfficerRank
            {
                PlayerId = _playerId,
                MovementDomain = domain,
                Level = level,
                Title = $"Rank {level}",
                MaxSoldiers = 100 * level,
                MaxAttachedSpecialists = level,
                IsUnlocked = true,
                InUse = true,
            });
        }
        await context.SaveChangesAsync();
    }

    /// <summary>Persists one rank level for the player in a domain with the given unlocked and in-use flags.</summary>
    private async Task SeedPlayerRankAsync(DomainType domain, int level, bool isUnlocked, bool inUse)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        context.PlayerOfficerRanks.Add(new PlayerOfficerRank
        {
            PlayerId = _playerId,
            MovementDomain = domain,
            Level = level,
            Title = $"Rank {level}",
            MaxSoldiers = 100 * level,
            MaxAttachedSpecialists = level,
            IsUnlocked = isUnlocked,
            InUse = inUse,
        });
        await context.SaveChangesAsync();
    }

    /// <summary>Persists a ladder of unlocked, in-use levels for the player in a domain with the given soldier ceilings, level 1 first.</summary>
    private async Task SeedPlayerRankCeilingsAsync(DomainType domain, params int?[] ceilings)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        for (int index = 0; index < ceilings.Length; index++)
        {
            context.PlayerOfficerRanks.Add(new PlayerOfficerRank
            {
                PlayerId = _playerId,
                MovementDomain = domain,
                Level = index + 1,
                Title = $"Rank {index + 1}",
                MaxSoldiers = ceilings[index],
                MaxAttachedSpecialists = index + 1,
                IsUnlocked = true,
                InUse = true,
            });
        }
        await context.SaveChangesAsync();
    }

    /// <summary>Runs an organisation structure save for the player on its own context, one tier per multiplier.</summary>
    private async Task<ServiceResultBase> SaveStructureAsync(int tagId, params int[] multipliers)
    {
        List<SaveOrganisationTierDto> tiers =
        [
            .. multipliers.Select((multiplier, index) => new SaveOrganisationTierDto { TierIndex = index + 1, Name = $"Tier {index + 1}", Multiplier = multiplier }),
        ];

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        var handler = new SaveOrganisationStructureHandler(new NullLogger<SaveOrganisationStructureHandler>(), context);
        return await handler.Handle(new SaveOrganisationStructureRequest(_playerId, tagId, tiers), CancellationToken.None);
    }

    /// <summary>Runs a rank save for the player on its own context.</summary>
    private async Task<ServiceResultBase> SaveRanksAsync(List<SaveOfficerRankDto> ranks)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        var handler = new SaveOfficerRanksHandler(new NullLogger<SaveOfficerRanksHandler>(), context);
        return await handler.Handle(new SaveOfficerRanksRequest(_playerId, ranks), CancellationToken.None);
    }

    /// <summary>Reads one persisted rank row back on a fresh context.</summary>
    private async Task<PlayerOfficerRank> LoadRankAsync(DomainType domain, int level)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        return context.PlayerOfficerRanks.Single(r => r.PlayerId == _playerId && r.MovementDomain == domain && r.Level == level);
    }

    #endregion

    #region Officer ranks

    [Test, Description("With no persisted ranks, the code defaults are returned for every seeded domain.")]
    public async Task GetOfficerRanks_ReturnsDefaults_WhenNoneSaved()
    {
        await SeedGameAndPlayerAsync();

        var handler = new GetOfficerRanksHandler(DbFactory);
        ServiceResult<GetOfficerRanksResult> result = await handler.Handle(new GetOfficerRanksRequest(_playerId), CancellationToken.None);

        int expected = MilitaryOrganisationDefaults.SeededDomains.Count * Domain.Entities.Military.PlayerOfficerRank.MAX_LEVEL;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Success));
            Assert.That(result.SuccessValue!.Ranks, Has.Count.EqualTo(expected));
            // The top rank (level 6) has no soldier ceiling.
            Assert.That(result.SuccessValue!.Ranks.Where(r => r.Level == 6), Has.All.Matches<OfficerRankView>(r => r.MaxSoldiers == null));
        }
    }

    [Test, Description("Saved ranks round-trip: a bulk save is read back with the same values.")]
    public async Task SaveThenGetOfficerRanks_Roundtrips()
    {
        await SeedGameAndPlayerAsync();
        await SeedPlayerRanksAsync(DomainType.Land, 2);

        List<SaveOfficerRankDto> ranks =
        [
            new() { MovementDomain = DomainType.Land, Level = 1, Title = "Sergeant", InUse = true },
            new() { MovementDomain = DomainType.Land, Level = 2, Title = "Commander", InUse = true },
        ];

        await using (AscendantEmpireContext saveContext = await DbFactory.CreateDbContextAsync())
        {
            var saveHandler = new SaveOfficerRanksHandler(new NullLogger<SaveOfficerRanksHandler>(), saveContext);
            ServiceResultBase saveResult = await saveHandler.Handle(new SaveOfficerRanksRequest(_playerId, ranks), CancellationToken.None);
            Assert.That(saveResult.StatusCode, Is.EqualTo(ServiceResultStatus.SuccessNoContent));
        }

        var getHandler = new GetOfficerRanksHandler(DbFactory);
        ServiceResult<GetOfficerRanksResult> getResult = await getHandler.Handle(new GetOfficerRanksRequest(_playerId), CancellationToken.None);

        OfficerRankView? landLevel1 = getResult.SuccessValue!.Ranks.SingleOrDefault(r => r.MovementDomain == DomainType.Land && r.Level == 1);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(landLevel1, Is.Not.Null);
            Assert.That(landLevel1!.Title, Is.EqualTo("Sergeant"));
            Assert.That(landLevel1.MaxSoldiers, Is.EqualTo(100));
            // Land now has only the two saved levels; the other seeded domains fall back to defaults.
            Assert.That(getResult.SuccessValue!.Ranks.Count(r => r.MovementDomain == DomainType.Land), Is.EqualTo(2));
        }
    }

    [Test, Description("A duplicate (domain, level) in a save is rejected with a validation failure.")]
    public async Task SaveOfficerRanks_RejectsDuplicateLevel()
    {
        await SeedGameAndPlayerAsync();
        await SeedPlayerRanksAsync(DomainType.Land, 1);

        List<SaveOfficerRankDto> ranks =
        [
            new() { MovementDomain = DomainType.Land, Level = 1, Title = "A", InUse = true },
            new() { MovementDomain = DomainType.Land, Level = 1, Title = "B", InUse = true },
        ];

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        var handler = new SaveOfficerRanksHandler(new NullLogger<SaveOfficerRanksHandler>(), context);
        ServiceResultBase result = await handler.Handle(new SaveOfficerRanksRequest(_playerId, ranks), CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.GenericError));
            Assert.That(string.Join(" ", result.Errors), Does.Contain("multiple times"));
        }
    }

    [Test, Description("Unticking every level is refused, because level 1 must stay in use or the ladder would have a tier no rank commands.")]
    public async Task ShouldFailWhenNoLevelWouldBeLeftInUseAsync()
    {
        await SeedGameAndPlayerAsync();
        await SeedPlayerRanksAsync(DomainType.Land, 2);

        ServiceResultBase result = await SaveRanksAsync(
        [
            new() { MovementDomain = DomainType.Land, Level = 1, Title = "Rank 1", InUse = false },
            new() { MovementDomain = DomainType.Land, Level = 2, Title = "Rank 2", InUse = false },
        ]);

        PlayerOfficerRank levelOne = await LoadRankAsync(DomainType.Land, 1);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.GenericError));
            Assert.That(string.Join(" ", result.Errors), Does.Contain("contiguous"));
            Assert.That(levelOne.InUse, Is.True);
        }
    }

    [Test, Description("A domain with no stored rows falls back with only level 1 unlocked and in use, because the read side of the gate must not offer levels the player has not earned.")]
    public async Task ShouldReturnOnlyLevelOneUnlockedAndInUseWhenTheDomainHasNoRowsAsync()
    {
        await SeedGameAndPlayerAsync();

        var handler = new GetOfficerRanksHandler(DbFactory);
        ServiceResult<GetOfficerRanksResult> result = await handler.Handle(new GetOfficerRanksRequest(_playerId), CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.SuccessValue!.Ranks.Where(r => r.Level == 1), Has.All.Matches<OfficerRankView>(r => r.IsUnlocked && r.InUse));
            Assert.That(result.SuccessValue!.Ranks.Where(r => r.Level > 1), Has.All.Matches<OfficerRankView>(r => !r.IsUnlocked && !r.InUse));
        }
    }

    [Test, Description("A stored row's IsUnlocked is projected as stored, because defaulting it would hide an earned level or expose a locked one.")]
    public async Task ShouldProjectTheStoredUnlockedFlagWhenReadingPersistedRowsAsync()
    {
        await SeedGameAndPlayerAsync();
        await SeedPlayerRankAsync(DomainType.Land, 1, isUnlocked: true, inUse: true);
        await SeedPlayerRankAsync(DomainType.Land, 2, isUnlocked: true, inUse: false);
        await SeedPlayerRankAsync(DomainType.Land, 3, isUnlocked: false, inUse: false);

        var handler = new GetOfficerRanksHandler(DbFactory);
        ServiceResult<GetOfficerRanksResult> result = await handler.Handle(new GetOfficerRanksRequest(_playerId), CancellationToken.None);

        List<OfficerRankView> land = [.. result.SuccessValue!.Ranks.Where(r => r.MovementDomain == DomainType.Land)];
        using (Assert.EnterMultipleScope())
        {
            Assert.That(land.Select(r => r.IsUnlocked), Is.EqualTo(new[] { true, true, false }));
            Assert.That(land.Select(r => r.InUse), Is.EqualTo(new[] { true, false, false }));
        }
    }

    [Test, Description("Ticking a locked level is refused, because the whole gate would be decoration if a player could widen their own entitlement from the page that displays it.")]
    public async Task ShouldFailWhenTheLevelIsInUseButNotUnlockedAsync()
    {
        await SeedGameAndPlayerAsync();
        await SeedPlayerRankAsync(DomainType.Land, 1, isUnlocked: true, inUse: true);
        await SeedPlayerRankAsync(DomainType.Land, 2, isUnlocked: false, inUse: false);

        ServiceResultBase result = await SaveRanksAsync(
        [
            new() { MovementDomain = DomainType.Land, Level = 1, Title = "Rank 1", InUse = true },
            new() { MovementDomain = DomainType.Land, Level = 2, Title = "Rank 2", InUse = true },
        ]);

        PlayerOfficerRank levelTwo = await LoadRankAsync(DomainType.Land, 2);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.GenericError));
            Assert.That(string.Join(" ", result.Errors), Does.Contain("not unlocked"));
            Assert.That(levelTwo.InUse, Is.False);
            Assert.That(levelTwo.IsUnlocked, Is.False);
        }
    }

    [Test, Description("An unlocked level is left unlocked by a save, since the entitlement is the server's to write and the payload no longer carries it.")]
    public async Task ShouldPreserveTheUnlockedFlagWhenSavingAsync()
    {
        await SeedGameAndPlayerAsync();
        await SeedPlayerRankAsync(DomainType.Land, 1, isUnlocked: true, inUse: true);
        await SeedPlayerRankAsync(DomainType.Land, 2, isUnlocked: true, inUse: true);

        ServiceResultBase result = await SaveRanksAsync(
        [
            new() { MovementDomain = DomainType.Land, Level = 1, Title = "Rank 1", InUse = true },
            new() { MovementDomain = DomainType.Land, Level = 2, Title = "Rank 2", InUse = false },
        ]);

        PlayerOfficerRank levelTwo = await LoadRankAsync(DomainType.Land, 2);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.SuccessNoContent));
            Assert.That(levelTwo.InUse, Is.False);
            Assert.That(levelTwo.IsUnlocked, Is.True);
        }
    }

    [Test, Description("A gap in the in-use levels is refused, because titles are compacted and then indexed positionally, so levels 1 and 3 would leave no answer for which rank commands tier 2.")]
    public async Task ShouldFailWhenTheInUseLevelsAreNotContiguousAsync()
    {
        await SeedGameAndPlayerAsync();
        await SeedPlayerRanksAsync(DomainType.Land, 3);

        ServiceResultBase result = await SaveRanksAsync(
        [
            new() { MovementDomain = DomainType.Land, Level = 1, Title = "Rank 1", InUse = true },
            new() { MovementDomain = DomainType.Land, Level = 2, Title = "Rank 2", InUse = false },
            new() { MovementDomain = DomainType.Land, Level = 3, Title = "Rank 3", InUse = true },
        ]);

        PlayerOfficerRank levelTwo = await LoadRankAsync(DomainType.Land, 2);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.GenericError));
            Assert.That(string.Join(" ", result.Errors), Does.Contain("contiguous"));
            Assert.That(levelTwo.InUse, Is.True);
        }
    }

    [Test, Description("A level the game never seeded is refused rather than inserted, because an inserted row would carry no entitlement and the reconciler never inserts.")]
    public async Task ShouldFailWhenTheDomainAndLevelWereNeverSeededAsync()
    {
        await SeedGameAndPlayerAsync();
        await SeedPlayerRanksAsync(DomainType.Land, 1);

        ServiceResultBase result = await SaveRanksAsync(
        [
            new() { MovementDomain = DomainType.Land, Level = 1, Title = "Rank 1", InUse = true },
            new() { MovementDomain = DomainType.Land, Level = 2, Title = "Rank 2", InUse = true },
        ]);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.GenericError));
            Assert.That(string.Join(" ", result.Errors), Does.Contain("does not exist"));
            Assert.That(context.PlayerOfficerRanks.Count(r => r.PlayerId == _playerId), Is.EqualTo(1));
        }
    }

    [Test, Description("A row the payload leaves out survives the save, because deleting it would discard an earned entitlement nothing could restore.")]
    public async Task ShouldKeepTheRowWhenThePayloadOmitsItAsync()
    {
        await SeedGameAndPlayerAsync();
        await SeedPlayerRanksAsync(DomainType.Land, 2);

        ServiceResultBase result = await SaveRanksAsync(
        [
            new() { MovementDomain = DomainType.Land, Level = 1, Title = "Renamed", InUse = true },
        ]);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        PlayerOfficerRank? levelTwo = context.PlayerOfficerRanks.SingleOrDefault(r => r.PlayerId == _playerId && r.Level == 2);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.SuccessNoContent));
            Assert.That(levelTwo, Is.Not.Null);
            Assert.That(levelTwo!.IsUnlocked, Is.True);
        }
    }

    [Test, Description("A blank title leaves the stored one alone, so unticking a level cannot erase the name the server is now the only source of.")]
    public async Task ShouldKeepTheStoredTitleWhenThePayloadSendsItBlankAsync()
    {
        await SeedGameAndPlayerAsync();
        await SeedPlayerRanksAsync(DomainType.Land, 2);

        ServiceResultBase result = await SaveRanksAsync(
        [
            new() { MovementDomain = DomainType.Land, Level = 1, Title = "Rank 1", InUse = true },
            new() { MovementDomain = DomainType.Land, Level = 2, Title = "   ", InUse = false },
        ]);

        PlayerOfficerRank levelTwo = await LoadRankAsync(DomainType.Land, 2);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.SuccessNoContent));
            Assert.That(levelTwo.Title, Is.EqualTo("Rank 2"));
            Assert.That(levelTwo.InUse, Is.False);
        }
    }

    #endregion

    #region Organisation structures

    [Test, Description("Only MilitaryOrganisationalGroup tags are returned for the combo box feed.")]
    public async Task GetOrganisationTags_ReturnsOnlyOrganisationGroupTags()
    {
        await SeedGameAndPlayerAsync();
        await SeedTagAsync("infantry", "Infantry", TagType.MilitaryOrganisationalGroup);
        await SeedTagAsync("stealth", "Stealth", TagType.Combat);

        var handler = new GetOrganisationTagsHandler(DbFactory);
        ServiceResult<GetOrganisationTagsResult> result = await handler.Handle(new GetOrganisationTagsRequest(), CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Success));
            Assert.That(result.SuccessValue!.Tags, Has.Count.EqualTo(1));
            Assert.That(result.SuccessValue!.Tags.Single().Code, Is.EqualTo("infantry"));
        }
    }

    [Test, Description("A tag with no saved structure returns the code default, flagged IsDefault.")]
    public async Task GetOrganisationStructure_ReturnsDefault_WhenNoneSaved()
    {
        await SeedGameAndPlayerAsync();
        int tagId = await SeedTagAsync("infantry", "Infantry", TagType.MilitaryOrganisationalGroup);

        var handler = new GetOrganisationStructureHandler(DbFactory);
        ServiceResult<OrganisationStructureView> result = await handler.Handle(new GetOrganisationStructureRequest(_playerId, tagId), CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Success));
            Assert.That(result.SuccessValue!.IsDefault, Is.True);
            Assert.That(result.SuccessValue!.RankMaxSoldiers, Is.Empty);
            Assert.That(result.SuccessValue!.Tiers, Has.Count.EqualTo(MilitaryOrganisationDefaults.DefaultStructureTiers.Count));
        }
    }

    [Test, Description("The ranged tag defaults to its own shape rather than the infantry fallback, so a blowgun formation starts at 5 soldiers.")]
    public async Task GetOrganisationStructure_ReturnsTheTagsOwnShape_WhenOneIsAuthored()
    {
        await SeedGameAndPlayerAsync();
        int tagId = await SeedOrgTagWithDomainAsync("ranged", "Ranged", DomainType.Land);
        await SeedPlayerRanksAsync(DomainType.Land, 3);

        var handler = new GetOrganisationStructureHandler(DbFactory);
        ServiceResult<OrganisationStructureView> result = await handler.Handle(new GetOrganisationStructureRequest(_playerId, tagId), CancellationToken.None);

        int[] multipliers = [.. result.SuccessValue!.Tiers.OrderBy(tier => tier.TierIndex).Select(tier => tier.Multiplier)];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.SuccessValue!.IsDefault, Is.True);
            Assert.That(multipliers, Is.EqualTo(new[] { 5, 2, 3 }), "The ranged shape is 5 soldiers, then fan-outs of 2 and 3.");
        }
    }

    [Test, Description("Requesting a structure for a non-organisation tag is a not-found.")]
    public async Task GetOrganisationStructure_NotFound_ForNonOrgTag()
    {
        await SeedGameAndPlayerAsync();
        int tagId = await SeedTagAsync("stealth", "Stealth", TagType.Combat);

        var handler = new GetOrganisationStructureHandler(DbFactory);
        ServiceResult<OrganisationStructureView> result = await handler.Handle(new GetOrganisationStructureRequest(_playerId, tagId), CancellationToken.None);

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
    }

    [Test, Description("Saving a structure then re-saving replaces the tier set; the read reflects the latest save.")]
    public async Task SaveThenGetOrganisationStructure_RoundtripsAndReplaces()
    {
        await SeedGameAndPlayerAsync();
        int tagId = await SeedTagAsync("infantry", "Infantry", TagType.MilitaryOrganisationalGroup);

        async Task SaveAsync(IReadOnlyCollection<SaveOrganisationTierDto> tiers)
        {
            await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
            var handler = new SaveOrganisationStructureHandler(new NullLogger<SaveOrganisationStructureHandler>(), context);
            ServiceResultBase result = await handler.Handle(new SaveOrganisationStructureRequest(_playerId, tagId, tiers), CancellationToken.None);
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.SuccessNoContent));
        }

        // First save: three tiers.
        await SaveAsync(
        [
            new() { TierIndex = 1, Name = "Squad", Multiplier = 8 },
            new() { TierIndex = 2, Name = "Platoon", Multiplier = 4 },
            new() { TierIndex = 3, Name = "Company", Multiplier = 3 },
        ]);

        // Second save: two tiers — should replace, not merge.
        await SaveAsync(
        [
            new() { TierIndex = 1, Name = "Ship", Multiplier = 1 },
            new() { TierIndex = 2, Name = "Squadron", Multiplier = 3 },
        ]);

        var getHandler = new GetOrganisationStructureHandler(DbFactory);
        ServiceResult<OrganisationStructureView> result = await getHandler.Handle(new GetOrganisationStructureRequest(_playerId, tagId), CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.SuccessValue!.IsDefault, Is.False);
            Assert.That(result.SuccessValue!.Tiers, Has.Count.EqualTo(2));
            Assert.That(result.SuccessValue!.Tiers.OrderBy(t => t.TierIndex).First().Name, Is.EqualTo("Ship"));
        }
    }

    [Test, Description("A structure with more than the maximum number of tiers is rejected.")]
    public async Task SaveOrganisationStructure_RejectsTooManyTiers()
    {
        await SeedGameAndPlayerAsync();
        int tagId = await SeedTagAsync("infantry", "Infantry", TagType.MilitaryOrganisationalGroup);

        // Six tiers — one over the maximum of five.
        List<SaveOrganisationTierDto> tiers =
        [
            new() { TierIndex = 1, Name = "T1", Multiplier = 10 },
            new() { TierIndex = 2, Name = "T2", Multiplier = 2 },
            new() { TierIndex = 3, Name = "T3", Multiplier = 2 },
            new() { TierIndex = 4, Name = "T4", Multiplier = 2 },
            new() { TierIndex = 5, Name = "T5", Multiplier = 2 },
            new() { TierIndex = 6, Name = "T6", Multiplier = 2 },
        ];

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        var handler = new SaveOrganisationStructureHandler(new NullLogger<SaveOrganisationStructureHandler>(), context);
        ServiceResultBase result = await handler.Handle(new SaveOrganisationStructureRequest(_playerId, tagId, tiers), CancellationToken.None);

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.GenericError));
    }

    #endregion

    #region Tier cap and ladder

    [Test, Description("A domain-tagged hierarchy's tier cap equals its unlocked in-use ranks, and the default tiers are trimmed to it.")]
    public async Task GetOrganisationStructure_DerivesTierCapFromDomainRanks()
    {
        await SeedGameAndPlayerAsync();
        int tagId = await SeedOrgTagWithDomainAsync("fighter_wing", "Fighter Wing", DomainType.Air);
        await SeedPlayerRanksAsync(DomainType.Air, 3);

        var handler = new GetOrganisationStructureHandler(DbFactory);
        ServiceResult<OrganisationStructureView> result = await handler.Handle(new GetOrganisationStructureRequest(_playerId, tagId), CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.SuccessValue!.MovementDomain, Is.EqualTo(DomainType.Air));
            Assert.That(result.SuccessValue!.MaxTiers, Is.EqualTo(3));
            Assert.That(result.SuccessValue!.RankTitles, Has.Count.EqualTo(3));
            Assert.That(result.SuccessValue!.RankMaxSoldiers, Is.EqualTo(new int?[] { 100, 200, 300 }));
            Assert.That(result.SuccessValue!.Tiers, Has.Count.EqualTo(3));
        }
    }

    [Test, Description("Saving more tiers than the domain's rank ladder allows is rejected.")]
    public async Task SaveOrganisationStructure_RejectsTiersOverDomainCap()
    {
        await SeedGameAndPlayerAsync();
        int tagId = await SeedOrgTagWithDomainAsync("fighter_wing", "Fighter Wing", DomainType.Air);
        await SeedPlayerRanksAsync(DomainType.Air, 2);

        List<SaveOrganisationTierDto> tiers =
        [
            new() { TierIndex = 1, Name = "Flight", Multiplier = 4 },
            new() { TierIndex = 2, Name = "Squadron", Multiplier = 3 },
            new() { TierIndex = 3, Name = "Wing", Multiplier = 2 },
        ];

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        var handler = new SaveOrganisationStructureHandler(new NullLogger<SaveOrganisationStructureHandler>(), context);
        ServiceResultBase result = await handler.Handle(new SaveOrganisationStructureRequest(_playerId, tagId, tiers), CancellationToken.None);

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.GenericError));
    }

    [Test, Description("A level the player has ticked but not yet unlocked is left out of the ladder, so a stale or hand-edited row cannot widen the tier cap.")]
    public async Task ShouldExcludeTheLevelFromTheLadderWhenItIsInUseButLockedAsync()
    {
        await SeedGameAndPlayerAsync();
        await SeedPlayerRankAsync(DomainType.Land, level: 1, isUnlocked: true, inUse: true);
        await SeedPlayerRankAsync(DomainType.Land, level: 2, isUnlocked: false, inUse: true);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        IReadOnlyList<string> titles = await OfficerRankLadder.GetInUseRankTitlesAsync(context, _playerId, DomainType.Land, CancellationToken.None);

        Assert.That(titles, Is.EqualTo(new[] { "Rank 1" }));
    }

    [Test, Description("A domain the game never seeded falls back to its bottom level alone, because handing it the whole default ladder would give that domain maximum depth for free.")]
    public async Task ShouldReturnOnlyTheBottomLevelWhenTheDomainHasNoRowsAsync()
    {
        await SeedGameAndPlayerAsync();

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        IReadOnlyList<string> titles = await OfficerRankLadder.GetInUseRankTitlesAsync(context, _playerId, DomainType.NearEarthOrbit, CancellationToken.None);

        Assert.That(titles, Has.Count.EqualTo(1));
    }

    [Test, Description("Rows that exist but are none both unlocked and in use still give titles and ceilings of the same length, because the organisation handler indexes them together.")]
    public async Task ShouldKeepTitlesAndCeilingsTheSameLengthWhenNoRowIsUnlockedAndInUseAsync()
    {
        await SeedGameAndPlayerAsync();
        await SeedPlayerRankAsync(DomainType.Land, level: 1, isUnlocked: false, inUse: false);
        await SeedPlayerRankAsync(DomainType.Land, level: 2, isUnlocked: false, inUse: true);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        IReadOnlyList<string> titles = await OfficerRankLadder.GetInUseRankTitlesAsync(context, _playerId, DomainType.Land, CancellationToken.None);
        IReadOnlyList<int?> ceilings = await OfficerRankLadder.GetInUseRankCeilingsAsync(context, _playerId, DomainType.Land, CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(titles, Has.Count.EqualTo(1));
            Assert.That(ceilings, Has.Count.EqualTo(titles.Count));
        }
    }

    [Test, Description("A bottom tier larger than its rank's ceiling is refused, which is what makes an unlocked level mean a size limit on individuals rather than only a depth.")]
    public async Task ShouldFailWhenTheBottomTierExceedsItsRankCeilingAsync()
    {
        await SeedGameAndPlayerAsync();
        int tagId = await SeedOrgTagWithDomainAsync("infantry", "Infantry", DomainType.Land);
        await SeedPlayerRankCeilingsAsync(DomainType.Land, 44);

        ServiceResultBase result = await SaveStructureAsync(tagId, 45);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.GenericError));
            Assert.That(string.Join(" ", result.Errors), Does.Contain("Tier 1").And.Contain("45").And.Contain("44"));
        }
    }

    [Test, Description("A compounded tier size above its own rank's ceiling is refused, because the limit is what that officer can lead rather than what the tier below multiplied to.")]
    public async Task ShouldFailWhenACompoundedTierSizeExceedsItsRankCeilingAsync()
    {
        await SeedGameAndPlayerAsync();
        int tagId = await SeedOrgTagWithDomainAsync("infantry", "Infantry", DomainType.Land);
        await SeedPlayerRankCeilingsAsync(DomainType.Land, 100, 200);

        ServiceResultBase result = await SaveStructureAsync(tagId, 10, 21);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.GenericError));
            Assert.That(string.Join(" ", result.Errors), Does.Contain("Tier 2").And.Contain("210").And.Contain("200"));
        }
    }

    [Test, Description("A tier sized exactly to its ceiling is accepted, since the ceiling is the most a formation may hold rather than one more than it.")]
    public async Task ShouldSucceedWhenATierSitsExactlyOnItsRankCeilingAsync()
    {
        await SeedGameAndPlayerAsync();
        int tagId = await SeedOrgTagWithDomainAsync("infantry", "Infantry", DomainType.Land);
        await SeedPlayerRankCeilingsAsync(DomainType.Land, 100, 200);

        ServiceResultBase result = await SaveStructureAsync(tagId, 100, 2);

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.SuccessNoContent));
    }

    [Test, Description("A rank with no ceiling of its own imposes none, which is the top rank's documented state.")]
    public async Task ShouldSucceedWhenTheRankHasNoCeilingAsync()
    {
        await SeedGameAndPlayerAsync();
        int tagId = await SeedOrgTagWithDomainAsync("infantry", "Infantry", DomainType.Land);
        await SeedPlayerRankCeilingsAsync(DomainType.Land, 10, null);

        ServiceResultBase result = await SaveStructureAsync(tagId, 10, 1_000);

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.SuccessNoContent));
    }

    [Test, Description("Tiers are compounded in tier order whatever order the request lists them, because the size of a tier is what sits beneath it rather than what arrived before it.")]
    public async Task ShouldSucceedWhenTheTiersArriveOutOfOrderAsync()
    {
        await SeedGameAndPlayerAsync();
        int tagId = await SeedOrgTagWithDomainAsync("infantry", "Infantry", DomainType.Land);
        await SeedPlayerRankCeilingsAsync(DomainType.Land, 100, 1_000);

        List<SaveOrganisationTierDto> tiers =
        [
            new() { TierIndex = 2, Name = "Tier 2", Multiplier = 50 },
            new() { TierIndex = 1, Name = "Tier 1", Multiplier = 10 },
        ];

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        var handler = new SaveOrganisationStructureHandler(new NullLogger<SaveOrganisationStructureHandler>(), context);
        ServiceResultBase result = await handler.Handle(new SaveOrganisationStructureRequest(_playerId, tagId, tiers), CancellationToken.None);

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.SuccessNoContent));
    }

    [Test, Description("A chain of very large multipliers is refused rather than wrapping into a small or negative size that slips under the ceiling.")]
    public async Task ShouldFailWhenCompoundedMultipliersWouldOverflowAsync()
    {
        await SeedGameAndPlayerAsync();
        int tagId = await SeedOrgTagWithDomainAsync("infantry", "Infantry", DomainType.Land);
        await SeedPlayerRankCeilingsAsync(DomainType.Land, null, null, 1_000);

        ServiceResultBase result = await SaveStructureAsync(tagId, 2_000_000_000, 2_000_000_000, 2_000_000_000);

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.GenericError));
    }

    [Test, Description("A level that is in use but locked contributes no ceiling, so the ceilings stay index-aligned with the titles and no tier is checked against another rank's limit.")]
    public async Task ShouldExcludeTheCeilingWhenTheLevelIsInUseButLockedAsync()
    {
        await SeedGameAndPlayerAsync();
        await SeedPlayerRankAsync(DomainType.Land, level: 1, isUnlocked: true, inUse: true);
        await SeedPlayerRankAsync(DomainType.Land, level: 2, isUnlocked: false, inUse: true);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        IReadOnlyList<int?> ceilings = await OfficerRankLadder.GetInUseRankCeilingsAsync(context, _playerId, DomainType.Land, CancellationToken.None);

        Assert.That(ceilings, Is.EqualTo(new int?[] { 100 }));
    }

    [Test, Description("A domain the game never seeded falls back to its bottom level's default ceiling alone, matching the titles so the lists stay the same length.")]
    public async Task ShouldReturnOnlyTheBottomLevelCeilingWhenTheDomainHasNoRowsAsync()
    {
        await SeedGameAndPlayerAsync();

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        IReadOnlyList<int?> ceilings = await OfficerRankLadder.GetInUseRankCeilingsAsync(context, _playerId, DomainType.NearEarthOrbit, CancellationToken.None);

        Assert.That(ceilings, Is.EqualTo(new int?[] { MilitaryOrganisationDefaults.RanksForDomain(DomainType.NearEarthOrbit)[0].MaxSoldiers }));
    }

    [Test, Description("A tag with no movement domain has no ladder to check against, so its structure saves unchecked rather than being refused for a ceiling that does not exist.")]
    public async Task ShouldSucceedWhenTheTagHasNoMovementDomainAsync()
    {
        await SeedGameAndPlayerAsync();
        int tagId = await SeedTagAsync("infantry", "Infantry", TagType.MilitaryOrganisationalGroup);

        ServiceResultBase result = await SaveStructureAsync(tagId, 50_000);

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.SuccessNoContent));
    }

    #endregion
}
