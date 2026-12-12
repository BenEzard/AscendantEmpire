using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Technologies.Handlers;
using AscendantEmpire.Application.Features.Technologies.Services;
using AscendantEmpire.BackendContracts.Technologies;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Entities.Structures;
using AscendantEmpire.Domain.Entities.Technologies;
using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.Domain.Enums.Structures;
using AscendantEmpire.Domain.Enums.Technologies;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AscendantEmpire.Tests.Features.Technologies;

/// <summary>
/// Tests the one owner of whether a Player's technology is Locked or Available.
/// </summary>
/// <remarks>
/// <para>
/// In-memory: the service is a graph walk over rows it loads itself. The three cases worth the most here are the <b>optional-prerequisite</b> rule, which the
/// design doc states and nothing else enforces; <b>idempotency</b>, which is what makes the reconcile safe to call freely and every race on it benign; and
/// <b>backfill</b>, which is the whole reason this is a service rather than a step inside the discovery handler.
/// </para>
/// <para>
/// Unlocked and Discovered rows are deliberately never touched, and that is asserted rather than assumed — a technology must not become unreachable again
/// because somebody re-authored its prerequisites.
/// </para>
/// </remarks>
[TestFixture]
internal class PlayerTechnologyAvailabilityServiceTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;

    private AscendantEmpireContext _context = null!;
    private PlayerTechnologyAvailabilityService _service = null!;
    private int _playerId;

    [SetUp]
    public async Task SetUpService()
    {
        _context = await DbFactory.CreateDbContextAsync();
        _service = new PlayerTechnologyAvailabilityService(NullLogger<PlayerTechnologyAvailabilityService>.Instance);

        _context.GameIndex.Add(new GameIndex
        {
            Id = _GAME_ID,
            GameName = "Fixture",
            CampaignMapIndexId = 1,
            NumberOfPlayers = 1,
            CreationStatus = GameCreationStatus.SetupComplete,
            PlayStatus = GamePlayStatus.AwaitingPlayers,
            CreatedAt = DateTimeOffset.UtcNow,
            GenerationSeed = 1,
            BattleMapSize = 30
        });

        var player = new Player
        {
            GameId = _GAME_ID,
            RulerTitle = "Chief",
            RulerName = "Fixture",
            FactionName = "Fixture",
            PeopleName = "People",
            Demonym = "Person",
            Language = "Language",
            RulerPortraitPath = "/portraits/01_western_king.png"
        };

        _context.Players.Add(player);
        await _context.SaveChangesAsync();

        _playerId = player.Id;
    }

    [TearDown]
    public void DisposeContext()
    {
        _context?.Dispose();
    }

    [Test, Description("A technology with no prerequisites is available, so a tree always has a way in.")]
    public async Task ShouldMakeARootAvailable()
    {
        await SeedCatalogueAsync([Technology("Root")]);
        await SeedPlayerRowsAsync();

        await ReconcileAsync();

        Assert.That(await StatusOfAsync("Root"), Is.EqualTo(TechnologyStatus.Available));
    }

    [Test, Description("A technology whose mandatory prerequisite is undiscovered stays locked, which is most of the tree on turn one.")]
    public async Task ShouldLeaveATechnologyWithAnUnmetMandatoryPrerequisiteLocked()
    {
        await SeedCatalogueAsync(
        [
            Technology("Root"),
            Technology("Child") with { Prerequisites = [Mandatory("Root")] }
        ]);
        await SeedPlayerRowsAsync();

        await ReconcileAsync();

        Assert.That(await StatusOfAsync("Child"), Is.EqualTo(TechnologyStatus.Locked));
    }

    [Test, Description("Discovering a prerequisite makes its dependent available, which is the discovery cascade the whole tree advances by.")]
    public async Task ShouldMakeADependentAvailableOnceItsPrerequisiteIsDiscovered()
    {
        await SeedCatalogueAsync(
        [
            Technology("Root"),
            Technology("Child") with { Prerequisites = [Mandatory("Root")] }
        ]);
        await SeedPlayerRowsAsync();
        await MarkDiscoveredAsync("Root");

        await ReconcileAsync();

        Assert.That(await StatusOfAsync("Child"), Is.EqualTo(TechnologyStatus.Available));
    }

    [Test, Description("All mandatory prerequisites must be met, not merely one, so a technology needing two is still locked on one.")]
    public async Task ShouldRequireEveryMandatoryPrerequisite()
    {
        await SeedCatalogueAsync(
        [
            Technology("First"),
            Technology("Second"),
            Technology("Child") with { Prerequisites = [Mandatory("First"), Mandatory("Second")] }
        ]);
        await SeedPlayerRowsAsync();
        await MarkDiscoveredAsync("First");

        await ReconcileAsync();

        Assert.That(await StatusOfAsync("Child"), Is.EqualTo(TechnologyStatus.Locked));

        await MarkDiscoveredAsync("Second");
        await ReconcileAsync();

        Assert.That(await StatusOfAsync("Child"), Is.EqualTo(TechnologyStatus.Available));
    }

    [Test, Description("One of several optional prerequisites is enough, which is the rule the optional kind exists for.")]
    public async Task ShouldAcceptOneOfSeveralOptionalPrerequisites()
    {
        await SeedCatalogueAsync(
        [
            Technology("FirstWay"),
            Technology("SecondWay"),
            Technology("Child") with { Prerequisites = [Optional("FirstWay"), Optional("SecondWay")] }
        ]);
        await SeedPlayerRowsAsync();
        await MarkDiscoveredAsync("SecondWay");

        await ReconcileAsync();

        Assert.That(await StatusOfAsync("Child"), Is.EqualTo(TechnologyStatus.Available));
    }

    [Test, Description("No optional prerequisite met leaves the technology locked, so optional means 'one of these' rather than 'ignorable'.")]
    public async Task ShouldLockATechnologyWithNoOptionalPrerequisiteMet()
    {
        await SeedCatalogueAsync(
        [
            Technology("FirstWay"),
            Technology("SecondWay"),
            Technology("Child") with { Prerequisites = [Optional("FirstWay"), Optional("SecondWay")] }
        ]);
        await SeedPlayerRowsAsync();

        await ReconcileAsync();

        Assert.That(await StatusOfAsync("Child"), Is.EqualTo(TechnologyStatus.Locked));
    }

    [Test, Description("Mandatory and optional prerequisites both apply together: every mandatory plus at least one optional.")]
    public async Task ShouldRequireEveryMandatoryAndOneOptionalTogether()
    {
        await SeedCatalogueAsync(
        [
            Technology("Must"),
            Technology("EitherA"),
            Technology("EitherB"),
            Technology("Child") with { Prerequisites = [Mandatory("Must"), Optional("EitherA"), Optional("EitherB")] }
        ]);
        await SeedPlayerRowsAsync();

        // The optional arm alone is not enough while the mandatory one is unmet.
        await MarkDiscoveredAsync("EitherA");
        await ReconcileAsync();

        Assert.That(await StatusOfAsync("Child"), Is.EqualTo(TechnologyStatus.Locked));

        await MarkDiscoveredAsync("Must");
        await ReconcileAsync();

        Assert.That(await StatusOfAsync("Child"), Is.EqualTo(TechnologyStatus.Available));
    }

    [Test, Description("An Unlocked row is left alone, because paying the acquisition cost is a fact about what the Player did, not a derivation.")]
    public async Task ShouldNotTouchAnUnlockedRow()
    {
        await SeedCatalogueAsync([Technology("Root")]);
        await SeedPlayerRowsAsync();
        await SetStatusAsync("Root", TechnologyStatus.Unlocked, acquisitionPaidOnRound: 3);

        await ReconcileAsync();

        Assert.Multiple(async () =>
        {
            Assert.That(await StatusOfAsync("Root"), Is.EqualTo(TechnologyStatus.Unlocked));
            Assert.That((await RowAsync("Root")).AcquisitionPaidOnRound, Is.EqualTo(3));
        });
    }

    [Test, Description("A Discovered row survives its prerequisites being re-authored, so a catalogue edit cannot take a technology back off a Player.")]
    public async Task ShouldNotRelockADiscoveredTechnologyWhenItsPrerequisitesChange()
    {
        await SeedCatalogueAsync([Technology("Root"), Technology("Child")]);
        await SeedPlayerRowsAsync();
        await MarkDiscoveredAsync("Child");

        // Child now needs something the Player has not discovered, which it did not need when they discovered it.
        await SeedCatalogueAsync([Technology("Child") with { Prerequisites = [Mandatory("Root")] }]);

        await ReconcileAsync();

        Assert.That(await StatusOfAsync("Child"), Is.EqualTo(TechnologyStatus.Discovered));
    }

    [Test, Description("A second reconcile changes nothing, which is what makes it safe to call freely and every race on it benign.")]
    public async Task ShouldBeIdempotent()
    {
        await SeedCatalogueAsync(
        [
            Technology("Root"),
            Technology("Child") with { Prerequisites = [Mandatory("Root")] }
        ]);
        await SeedPlayerRowsAsync();
        await MarkDiscoveredAsync("Root");

        AvailabilityReconcileResult firstPass = await ReconcileAsync();
        AvailabilityReconcileResult secondPass = await ReconcileAsync();

        Assert.Multiple(() =>
        {
            Assert.That(firstPass.ChangedCount, Is.GreaterThan(0));
            Assert.That(secondPass.ChangedCount, Is.Zero, "nothing was left to put right");
        });
    }

    [Test, Description("A technology seeded after the game was set up is backfilled, which is the only way back from a catalogue edit mid-game.")]
    public async Task ShouldBackfillATechnologySeededAfterSetup()
    {
        await SeedCatalogueAsync([Technology("Root")]);
        await SeedPlayerRowsAsync();
        await ReconcileAsync();

        // A new technology arrives in a catalogue the Player's game was set up before.
        await SeedCatalogueAsync([Technology("LaterArrival") with { DirectedRequired = 250 }]);

        AvailabilityReconcileResult result = await ReconcileAsync();

        PlayerTechnology backfilled = await RowAsync("LaterArrival");

        Assert.Multiple(() =>
        {
            Assert.That(result.ChangedCount, Is.GreaterThan(0));
            Assert.That(backfilled.GameId, Is.EqualTo(_GAME_ID));
            Assert.That(backfilled.DirectedRequired, Is.EqualTo(250));
            Assert.That(backfilled.DirectedPoints, Is.Zero);

            // It has no prerequisites, so the same pass that created it also found it available.
            Assert.That(backfilled.Status, Is.EqualTo(TechnologyStatus.Available));
        });
    }

    [Test, Description("A whole game reconciles every player independently, so one player's discoveries never unlock another's tree.")]
    public async Task ShouldReconcileEveryPlayerInTheGameIndependently()
    {
        var second = new Player
        {
            GameId = _GAME_ID,
            RulerTitle = "Chief",
            RulerName = "Second",
            FactionName = "Second",
            PeopleName = "People",
            Demonym = "Person",
            Language = "Language",
            RulerPortraitPath = "/portraits/01_western_king.png"
        };

        _context.Players.Add(second);
        await _context.SaveChangesAsync();

        await SeedCatalogueAsync(
        [
            Technology("Root"),
            Technology("Child") with { Prerequisites = [Mandatory("Root")] }
        ]);

        await SeedPlayerRowsAsync();
        await SeedPlayerRowsAsync(second.Id);
        await MarkDiscoveredAsync("Root");

        await _service.ReconcileGameAsync(_context, _GAME_ID, CancellationToken.None);
        await _context.SaveChangesAsync();

        Assert.Multiple(async () =>
        {
            Assert.That(await StatusOfAsync("Child"), Is.EqualTo(TechnologyStatus.Available));
            Assert.That(await StatusOfAsync("Child", second.Id), Is.EqualTo(TechnologyStatus.Locked));
        });
    }

    #region Newly available reporting

    [Test, Description("Discovering a prerequisite reports the dependents it opened up, since nothing else can tell the notification step which technologies to name.")]
    public async Task ShouldReportDependentsWhenPrerequisiteDiscovered()
    {
        await SeedCatalogueAsync(
        [
            Technology("Root"),
            Technology("FirstChild") with { Prerequisites = [Mandatory("Root")] },
            Technology("SecondChild") with { Prerequisites = [Mandatory("Root")] }
        ]);
        await SeedPlayerRowsAsync();
        await ReconcileAsync();
        await MarkDiscoveredAsync("Root");

        AvailabilityReconcileResult result = await ReconcileAsync();

        int[] expected = [await TechnologyIdAsync("FirstChild"), await TechnologyIdAsync("SecondChild")];

        Assert.That(result.NewlyAvailableTechnologyIds, Is.EquivalentTo(expected));
    }

    [Test, Description("A row the same call backfilled is left out, so a catalogue re-seed does not announce every newly-seeded technology as this Round's news.")]
    public async Task ShouldExcludeBackfilledRowsWhenCatalogueGainedTechnologies()
    {
        await SeedCatalogueAsync([Technology("Root")]);
        await SeedPlayerRowsAsync();
        await ReconcileAsync();

        // A technology with no prerequisites arrives in a catalogue the Player's game was set up before, so the same pass creates its row and finds it available.
        await SeedCatalogueAsync([Technology("LaterArrival")]);

        AvailabilityReconcileResult result = await ReconcileAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.ChangedCount, Is.GreaterThan(0), "the backfill is still work the reconcile did");
            Assert.That(result.NewlyAvailableTechnologyIds, Is.Empty, "a backfill is an authoring artefact rather than news the Player earned");
        });
    }

    [Test, Description("A second reconcile reports nothing, which is what makes the notification write safe against the step running twice.")]
    public async Task ShouldReportNothingWhenAlreadyReconciled()
    {
        await SeedCatalogueAsync(
        [
            Technology("Root"),
            Technology("Child") with { Prerequisites = [Mandatory("Root")] }
        ]);
        await SeedPlayerRowsAsync();
        await MarkDiscoveredAsync("Root");

        await ReconcileAsync();
        AvailabilityReconcileResult secondPass = await ReconcileAsync();

        Assert.That(secondPass.NewlyAvailableTechnologyIds, Is.Empty);
    }

    #endregion

    [Test, Description("A discovered prerequisite is not enough on its own, or the requirement would gate nothing.")]
    public async Task ShouldStayLockedWhenOnlyThePrerequisiteIsMet()
    {
        await SeedGatedAsync(SettlementsOn(1, BiomeType.Arid));
        await MarkDiscoveredAsync("Root");

        await ReconcileAsync();

        Assert.That(await StatusOfAsync("Gated"), Is.EqualTo(TechnologyStatus.Locked));
    }

    [Test, Description("A qualifying Settlement is not enough on its own, because the prerequisites still apply.")]
    public async Task ShouldStayLockedWhenOnlyTheRequirementIsMet()
    {
        await SeedGatedAsync(SettlementsOn(1, BiomeType.Arid));
        await AddSettlementAsync(BiomeType.Arid);

        await ReconcileAsync();

        Assert.That(await StatusOfAsync("Gated"), Is.EqualTo(TechnologyStatus.Locked));
    }

    [TestCase(true, Description = "The Settlement arriving last opens the technology and reports it as news.")]
    [TestCase(false, Description = "The discovery arriving last opens the technology and reports it as news.")]
    public async Task ShouldBecomeAvailableWhicheverConditionIsMetLast(bool isSettlementLast)
    {
        await SeedGatedAsync(SettlementsOn(1, BiomeType.Arid));

        if (isSettlementLast)
        {
            await MarkDiscoveredAsync("Root");
        }
        else
        {
            await AddSettlementAsync(BiomeType.Arid);
        }

        await ReconcileAsync();
        TechnologyStatus before = await StatusOfAsync("Gated");

        if (isSettlementLast)
        {
            await AddSettlementAsync(BiomeType.Arid);
        }
        else
        {
            await MarkDiscoveredAsync("Root");
        }

        AvailabilityReconcileResult result = await ReconcileAsync();
        int gatedId = await TechnologyIdAsync("Gated");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(before, Is.EqualTo(TechnologyStatus.Locked));
            Assert.That(await StatusOfAsync("Gated"), Is.EqualTo(TechnologyStatus.Available));
            Assert.That(result.NewlyAvailableTechnologyIds, Is.EquivalentTo(new[] { gatedId }));
        }
    }

    [TestCase(BiomeType.Arid, SettlementTier.Camp, true, false, Description = "A Camp does not count.")]
    [TestCase(BiomeType.Arid, SettlementTier.Village, false, false, Description = "An unfinished Settlement does not count.")]
    [TestCase(BiomeType.Arid, SettlementTier.Village, true, true, Description = "A Settlement another Player founded does not count, even once captured.")]
    [TestCase(BiomeType.Grassland, SettlementTier.Village, true, false, Description = "A Settlement on another biome does not count.")]
    public async Task ShouldNotCountASettlementThatDoesNotQualify(BiomeType biome, SettlementTier tier, bool isComplete, bool isFoundedByAnother)
    {
        await SeedGatedAsync(SettlementsOn(1, BiomeType.Arid));
        await MarkDiscoveredAsync("Root");

        int founderId = isFoundedByAnother ? (await AddSecondPlayerAsync()).Id : _playerId;
        await AddSettlementAsync(biome, tier: tier, isComplete: isComplete, foundingPlayerId: founderId, ownedByPlayerId: _playerId);

        await ReconcileAsync();

        Assert.That(await StatusOfAsync("Gated"), Is.EqualTo(TechnologyStatus.Locked));
    }

    [TestCase(true, Description = "A razed Settlement still counts, so an earned technology does not disappear.")]
    [TestCase(false, Description = "A captured Settlement still counts for its founder, so an earned technology does not disappear.")]
    public async Task ShouldCountASettlementItsFounderNoLongerHolds(bool isRazed)
    {
        await SeedGatedAsync(SettlementsOn(1, BiomeType.Arid));
        await MarkDiscoveredAsync("Root");

        int ownerId = isRazed ? _playerId : (await AddSecondPlayerAsync()).Id;
        await AddSettlementAsync(BiomeType.Arid, ownedByPlayerId: ownerId, removedOnTurnId: isRazed ? 9 : null);

        await ReconcileAsync();

        Assert.That(await StatusOfAsync("Gated"), Is.EqualTo(TechnologyStatus.Available));
    }

    [Test, Description("A geography filter reads the Settlement's own tile, which is what the terrain skills depend on.")]
    public async Task ShouldFilterByGeography()
    {
        await SeedGatedAsync(SettlementsOn(1, biome: null, CampaignMapGeographyType.Hilly));
        await MarkDiscoveredAsync("Root");

        await AddSettlementAsync(BiomeType.Arid, CampaignMapGeographyType.Flat);
        await ReconcileAsync();
        TechnologyStatus onFlat = await StatusOfAsync("Gated");

        await AddSettlementAsync(BiomeType.Arid, CampaignMapGeographyType.Hilly);
        await ReconcileAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(onFlat, Is.EqualTo(TechnologyStatus.Locked));
            Assert.That(await StatusOfAsync("Gated"), Is.EqualTo(TechnologyStatus.Available));
        }
    }

    [Test, Description("Both filters must be met by one Settlement, so two that each match a different filter do not add up to one that matches both.")]
    public async Task ShouldNotCombineTwoSettlementsToMeetBothFilters()
    {
        await SeedGatedAsync(SettlementsOn(1, BiomeType.Arid, CampaignMapGeographyType.Hilly));
        await MarkDiscoveredAsync("Root");

        await AddSettlementAsync(BiomeType.Arid, CampaignMapGeographyType.Flat);
        await AddSettlementAsync(BiomeType.Grassland, CampaignMapGeographyType.Hilly);
        await ReconcileAsync();
        TechnologyStatus withPartialMatches = await StatusOfAsync("Gated");

        await AddSettlementAsync(BiomeType.Arid, CampaignMapGeographyType.Hilly);
        await ReconcileAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(withPartialMatches, Is.EqualTo(TechnologyStatus.Locked));
            Assert.That(await StatusOfAsync("Gated"), Is.EqualTo(TechnologyStatus.Available));
        }
    }

    [Test, Description("With no filter every Settlement counts, wherever it stands.")]
    public async Task ShouldCountAnySettlementWhenNoFilterIsSet()
    {
        await SeedGatedAsync(SettlementsOn(2, biome: null));
        await MarkDiscoveredAsync("Root");
        await AddSettlementAsync(BiomeType.Arid);
        await AddSettlementAsync(BiomeType.Grassland, CampaignMapGeographyType.Hilly);

        await ReconcileAsync();

        Assert.That(await StatusOfAsync("Gated"), Is.EqualTo(TechnologyStatus.Available));
    }

    [TestCase(2, TechnologyStatus.Locked, Description = "One short of the count leaves it locked.")]
    [TestCase(3, TechnologyStatus.Available, Description = "Exactly the count opens it.")]
    public async Task ShouldNeedTheWholeRequiredCount(int founded, TechnologyStatus expected)
    {
        await SeedGatedAsync(SettlementsOn(3, BiomeType.Arid));
        await MarkDiscoveredAsync("Root");

        for (int index = 0; index < founded; index++)
        {
            await AddSettlementAsync(BiomeType.Arid);
        }

        await ReconcileAsync();

        Assert.That(await StatusOfAsync("Gated"), Is.EqualTo(expected));
    }

    [Test, Description("Several requirements are all needed, unlike optional prerequisites where one will do.")]
    public async Task ShouldNeedEveryRequirement()
    {
        await SeedGatedAsync(SettlementsOn(1, BiomeType.Arid), SettlementsOn(1, biome: null, CampaignMapGeographyType.Hilly));
        await MarkDiscoveredAsync("Root");

        await AddSettlementAsync(BiomeType.Arid, CampaignMapGeographyType.Flat);
        await ReconcileAsync();
        TechnologyStatus withOneMet = await StatusOfAsync("Gated");

        await AddSettlementAsync(BiomeType.Grassland, CampaignMapGeographyType.Hilly);
        await ReconcileAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(withOneMet, Is.EqualTo(TechnologyStatus.Locked));
            Assert.That(await StatusOfAsync("Gated"), Is.EqualTo(TechnologyStatus.Available));
        }
    }

    [Test, Description("Reconciling a whole game keeps each Player's Settlements apart, since they are all loaded together.")]
    public async Task ShouldCountEachPlayersSettlementsSeparatelyWhenReconcilingTheGame()
    {
        Player second = await AddSecondPlayerAsync();
        await SeedGatedAsync(SettlementsOn(1, BiomeType.Arid));
        await SeedPlayerRowsAsync(second.Id);
        await MarkDiscoveredAsync("Root");
        (await RowAsync("Root", second.Id)).Status = TechnologyStatus.Discovered;
        await AddSettlementAsync(BiomeType.Arid);

        await _service.ReconcileGameAsync(_context, _GAME_ID, CancellationToken.None);
        await _context.SaveChangesAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await StatusOfAsync("Gated"), Is.EqualTo(TechnologyStatus.Available));
            Assert.That(await StatusOfAsync("Gated", second.Id), Is.EqualTo(TechnologyStatus.Locked));
        }
    }

    [TestCase(TechnologyStatus.Unlocked, Description = "A technology already paid for is not taken away by a requirement added later.")]
    [TestCase(TechnologyStatus.Discovered, Description = "A technology already discovered is not taken away by a requirement added later.")]
    public async Task ShouldLeaveUnlockedAndDiscoveredAloneWhenARequirementIsNotMet(TechnologyStatus status)
    {
        await SeedGatedAsync(SettlementsOn(1, BiomeType.Arid));
        await SetStatusAsync("Gated", status);

        await ReconcileAsync();

        Assert.That(await StatusOfAsync("Gated"), Is.EqualTo(status));
    }

    [TestCase(false, Description = "One Player: a second pass must see the rows the first one added, or it adds the same key again and throws.")]
    [TestCase(true, Description = "A whole game: a second pass must see the rows the first one added, or it adds the same key again and throws.")]
    public async Task ShouldNotBackfillTheSameRowTwiceWhenReconciledTwiceBeforeSaving(bool isWholeGame)
    {
        await SeedCatalogueAsync([Technology("First"), Technology("Second")]);

        AvailabilityReconcileResult secondPass = default;

        for (int pass = 0; pass < 2; pass++)
        {
            secondPass = isWholeGame
                ? await _service.ReconcileGameAsync(_context, _GAME_ID, CancellationToken.None)
                : await _service.ReconcileAsync(_context, _GAME_ID, _playerId, CancellationToken.None);
        }

        await _context.SaveChangesAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(secondPass.ChangedCount, Is.Zero);
            Assert.That(await _context.PlayerTechnologies.CountAsync(), Is.EqualTo(await _context.Technologies.CountAsync()));
        }
    }

    /// <summary>
    /// Seeds <c>Root</c> and a <c>Gated</c> technology that needs it as well as the given requirements, with Locked rows for the fixture's Player.
    /// </summary>
    private async Task SeedGatedAsync(params UpsertTechnologyRequirementDto[] requirements)
    {
        _context.CampaignBiomes.AddRange(SeededBiomes.BuildAllExcept());
        _context.CampaignGeographies.AddRange(SeededGeographies.BuildAll());
        await _context.SaveChangesAsync();

        await SeedCatalogueAsync(
        [
            Technology("Root"),
            Technology("Gated") with { Prerequisites = [Mandatory("Root")], Requirements = requirements }
        ]);
        await SeedPlayerRowsAsync();
    }

    private static UpsertTechnologyRequirementDto SettlementsOn(int requiredCount, BiomeType? biome, CampaignMapGeographyType? geography = null)
    {
        return new UpsertTechnologyRequirementDto
        {
            Kind = TechnologyRequirementKind.SettlementCount,
            RequiredCount = requiredCount,
            BiomeTypeId = biome,
            CampaignMapGeographyTypeId = geography
        };
    }

    private async Task<Player> AddSecondPlayerAsync()
    {
        var second = new Player
        {
            GameId = _GAME_ID,
            RulerTitle = "Chief",
            RulerName = "Second",
            FactionName = "Second",
            PeopleName = "People",
            Demonym = "Person",
            Language = "Language",
            RulerPortraitPath = "/portraits/01_western_king.png"
        };

        _context.Players.Add(second);
        await _context.SaveChangesAsync();

        return second;
    }

    /// <summary>
    /// Adds a Settlement on a tile of its own, founded and held by the fixture's Player unless told otherwise.
    /// </summary>
    private async Task AddSettlementAsync(
        BiomeType biome,
        CampaignMapGeographyType geography = CampaignMapGeographyType.Flat,
        SettlementTier tier = SettlementTier.Village,
        bool isComplete = true,
        int? foundingPlayerId = null,
        int? ownedByPlayerId = null,
        int? removedOnTurnId = null)
    {
        int id = await _context.Settlements.CountAsync() + 1;

        _context.CampaignMaps.Add(new CampaignMap
        {
            CampaignMapId = id,
            GameId = _GAME_ID,
            XCoord = id,
            YCoord = 0,
            BiomeTypeId = biome,
            CampaignMapGeographyTypeId = geography,
            Biome = null!,
            Geography = null!,
            Game = null!,
            FirstVisitor = null,
            LastVisitor = null,
            OwnedBy = null
        });

        _context.StructureInstances.Add(new StructureInstance
        {
            Id = id,
            GameId = _GAME_ID,
            CampaignMapTileId = id,
            StructureId = 1,
            SlotType = TileSlotType.Primary,
            Position = PositionOnTile.WholeTile,
            OwnedByPlayerId = ownedByPlayerId ?? _playerId,
            CreatedOnTurnId = 1,
            BuildPointsProgress = 0,
            BuildPointsPerTurn = 1,
            CompletedOnTurnId = isComplete ? 2 : null,
            RemovedOnTurnId = removedOnTurnId
        });

        _context.Settlements.Add(new Settlement
        {
            Id = id,
            GameId = _GAME_ID,
            StructureInstanceId = id,
            FoundingPlayerId = foundingPlayerId ?? _playerId,
            Name = $"Settlement {id}",
            Tier = tier,
            Population = 100,
            FoundedOnRoundNumber = 1,
            FoundedOnTurnId = 1
        });

        await _context.SaveChangesAsync();
    }

    #region Helpers

    private static UpsertTechnologyDto Technology(string code)
    {
        return new UpsertTechnologyDto
        {
            Code = code,
            DisplayName = code,
            Era = TechnologyEra.Stone,
            DirectedRequired = 100
        };
    }

    private static UpsertTechnologyPrerequisiteDto Mandatory(string code)
    {
        return new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = code };
    }

    private static UpsertTechnologyPrerequisiteDto Optional(string code)
    {
        return new UpsertTechnologyPrerequisiteDto
        {
            PrerequisiteTechnologyCode = code,
            PrerequisiteKind = TechnologyPrerequisiteKind.Optional
        };
    }

    private async Task SeedCatalogueAsync(IReadOnlyCollection<UpsertTechnologyDto> technologies)
    {
        var handler = new UpsertTechnologiesHandler(NullLogger<UpsertTechnologiesHandler>.Instance, _context);

        ServiceResultBase result = await handler.Handle(new UpsertTechnologiesRequest(technologies), CancellationToken.None);

        Assert.That(result.HasSucceeded, Is.True, string.Join("; ", result.Errors));
    }

    /// <summary>
    /// Writes a Locked row for every catalogue technology, as game setup's generator would.
    /// </summary>
    private async Task SeedPlayerRowsAsync(int? playerId = null)
    {
        int targetPlayerId = playerId ?? _playerId;

        int[] alreadyHeld = await _context.PlayerTechnologies
            .Where(row => row.PlayerId == targetPlayerId)
            .Select(row => row.TechnologyId)
            .ToArrayAsync();

        List<Technology> catalogue = await _context.Technologies
            .Where(technology => !alreadyHeld.Contains(technology.Id))
            .ToListAsync();

        _context.PlayerTechnologies.AddRange(catalogue.Select(technology => new PlayerTechnology
        {
            PlayerId = targetPlayerId,
            TechnologyId = technology.Id,
            GameId = _GAME_ID,
            Status = TechnologyStatus.Locked,
            DirectedRequired = technology.DirectedRequired,
            ExperienceRequired = technology.ExperienceRequired,
            DiffusionRequired = technology.DiffusionRequired
        }));

        await _context.SaveChangesAsync();
    }

    private async Task<AvailabilityReconcileResult> ReconcileAsync()
    {
        AvailabilityReconcileResult result = await _service.ReconcileAsync(_context, _GAME_ID, _playerId, CancellationToken.None);
        await _context.SaveChangesAsync();

        return result;
    }

    private async Task<int> TechnologyIdAsync(string code)
    {
        return await _context.Technologies.Where(technology => technology.Code == code).Select(technology => technology.Id).SingleAsync();
    }

    private async Task MarkDiscoveredAsync(string code)
    {
        await SetStatusAsync(code, TechnologyStatus.Discovered, discoveredOnRound: 1);
    }

    private async Task SetStatusAsync(
        string code,
        TechnologyStatus status,
        int? acquisitionPaidOnRound = null,
        int? discoveredOnRound = null)
    {
        PlayerTechnology row = await RowAsync(code);

        row.Status = status;
        row.AcquisitionPaidOnRound = acquisitionPaidOnRound;
        row.DiscoveredOnRound = discoveredOnRound;

        await _context.SaveChangesAsync();
    }

    private async Task<PlayerTechnology> RowAsync(string code, int? playerId = null)
    {
        int technologyId = await _context.Technologies.Where(t => t.Code == code).Select(t => t.Id).SingleAsync();

        return await _context.PlayerTechnologies.SingleAsync(row => row.PlayerId == (playerId ?? _playerId) && row.TechnologyId == technologyId);
    }

    private async Task<TechnologyStatus> StatusOfAsync(string code, int? playerId = null)
    {
        return (await RowAsync(code, playerId)).Status;
    }

    #endregion
}
