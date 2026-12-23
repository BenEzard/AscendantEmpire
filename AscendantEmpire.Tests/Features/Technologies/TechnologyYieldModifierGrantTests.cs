using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.Biomes.Classes;
using AscendantEmpire.Application.Features.Maps.Biomes.Services;
using AscendantEmpire.Application.Features.Technologies.Handlers;
using AscendantEmpire.Application.Features.Technologies.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.Technologies;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Entities.Technologies;
using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Technologies;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AscendantEmpire.Tests.Features.Technologies;

/// <summary>
/// Tests that discovering a Technology with yield modifier grants changes the Player's effective sustenance values, from the upsert through to the reader.
/// </summary>
/// <remarks>
/// <para>
/// On the in-memory tier. The Technologies are authored here rather than taken from the seed, so a rebalance of the catalogue cannot move these figures: each
/// grant is +20%, and every base is a round number, so 30 becomes a clean 36 per grant.
/// </para>
/// <para>
/// Desert carries no Hunt base, which is what pins the rule that no modifier gives a resource to a biome that does not have it.
/// </para>
/// </remarks>
[TestFixture]
internal class TechnologyYieldModifierGrantTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _GRANT_PERCENT = 20;

    private const string _ARID_HUNT_AND_FORAGE = "AridHuntAndForage";
    private const string _ARID_HUNT = "AridHunt";
    private const string _HUNT_EVERYWHERE = "HuntEverywhere";

    private readonly PlayerYieldValueReader _reader = new();

    private readonly PlayerTechnologyYieldModifierService _service = new(NullLogger<PlayerTechnologyYieldModifierService>.Instance);

    private int _playerId;

    [SetUp]
    public async Task SeedCatalogueAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        // Terrain first: the technology upsert rejects a grant naming a biome that is missing or lacks the resource's base.
        context.CampaignGeographies.AddRange(SeededGeographies.BuildAll());
        context.CampaignBiomes.AddRange(
            BuildBiome(BiomeType.Arid, "Arid", forage: 30, hunt: 30, fodder: 30),
            BuildBiome(BiomeType.Grassland, "Grassland", forage: 40, hunt: 20, fodder: 50),
            BuildBiome(BiomeType.Desert, "Desert", forage: 10, hunt: null));
        context.CampaignBiomes.AddRange(SeededBiomes.BuildAllExcept(BiomeType.Arid, BiomeType.Grassland, BiomeType.Desert));

        Player player = BuildPlayer();
        context.Players.Add(player);

        await context.SaveChangesAsync();

        _playerId = player.Id;

        UpsertTechnologyDto[] technologies =
        [
            BuildTechnology(_ARID_HUNT_AND_FORAGE, Grant(TileResource.Hunt, BiomeType.Arid), Grant(TileResource.Forage, BiomeType.Arid)),
            BuildTechnology(_ARID_HUNT, Grant(TileResource.Hunt, BiomeType.Arid)),
            BuildTechnology(_HUNT_EVERYWHERE, Grant(TileResource.Hunt, biome: null))
        ];

        ServiceResultBase result = await new UpsertTechnologiesHandler(NullLogger<UpsertTechnologiesHandler>.Instance, context)
            .Handle(new UpsertTechnologiesRequest(technologies), CancellationToken.None);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));
    }

    [Test, Description("Discovering a biome-scoped grant raises each granted resource on that biome by the granted percentage of its base.")]
    public async Task ShouldRaiseEachGrantedResourceOnTheGrantedBiomeAsync()
    {
        await DiscoverAsync(_ARID_HUNT_AND_FORAGE);

        PlayerYieldValues values = await ReconcileAndReadAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(values.GetValue(BiomeType.Arid, SustenanceResource.Hunt), Is.EqualTo(ScaledAmount.FromWhole(36)));
            Assert.That(values.GetValue(BiomeType.Arid, SustenanceResource.Forage), Is.EqualTo(ScaledAmount.FromWhole(36)));
        }
    }

    [Test, Description("A grant naming one biome moves no other biome, so a biome-scoped Technology stays scoped.")]
    public async Task ShouldLeaveOtherBiomesAloneAsync()
    {
        await DiscoverAsync(_ARID_HUNT_AND_FORAGE);

        PlayerYieldValues values = await ReconcileAndReadAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(values.GetValue(BiomeType.Grassland, SustenanceResource.Hunt), Is.EqualTo(ScaledAmount.FromWhole(20)));
            Assert.That(values.GetValue(BiomeType.Grassland, SustenanceResource.Forage), Is.EqualTo(ScaledAmount.FromWhole(40)));
            Assert.That(values.GetValue(BiomeType.Desert, SustenanceResource.Forage), Is.EqualTo(ScaledAmount.FromWhole(10)));
        }
    }

    [Test, Description("Only the granted resources move, so a resource the biome has but the grant does not name keeps its base.")]
    public async Task ShouldLeaveUngrantedResourcesAloneAsync()
    {
        await DiscoverAsync(_ARID_HUNT_AND_FORAGE);

        PlayerYieldValues values = await ReconcileAndReadAsync();

        Assert.That(values.GetValue(BiomeType.Arid, SustenanceResource.Fodder), Is.EqualTo(ScaledAmount.FromWhole(30)));
    }

    [Test, Description("A Player who has not discovered the Technology gets the base values, since the modifier rows are what the bonus is made of.")]
    public async Task ShouldGiveNothingWhenTheTechnologyIsNotDiscoveredAsync()
    {
        PlayerYieldValues values = await ReconcileAndReadAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(values.GetValue(BiomeType.Arid, SustenanceResource.Hunt), Is.EqualTo(ScaledAmount.FromWhole(30)));
            Assert.That(values.GetValue(BiomeType.Arid, SustenanceResource.Forage), Is.EqualTo(ScaledAmount.FromWhole(30)));
        }
    }

    [Test, Description("An all-biomes Hunt bonus leaves a biome with no Hunt base null rather than zero, because no modifier gives a resource a biome lacks.")]
    public async Task ShouldBeInertWhereBiomeHasNoBaseAsync()
    {
        await DiscoverAsync(_HUNT_EVERYWHERE);

        PlayerYieldValues values = await ReconcileAndReadAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(values.GetValue(BiomeType.Desert, SustenanceResource.Hunt), Is.Null);
            Assert.That(values.GetValue(BiomeType.Arid, SustenanceResource.Hunt), Is.EqualTo(ScaledAmount.FromWhole(36)));
        }
    }

    [Test, Description("Two technologies granting the same resource and biome sum their percentages rather than compounding, so two fifths of 30 is 42.")]
    public async Task ShouldSumBothWhenTwoTechnologiesGrantTheSameResourceAndBiomeAsync()
    {
        await DiscoverAsync(_ARID_HUNT_AND_FORAGE);
        await DiscoverAsync(_ARID_HUNT);

        PlayerYieldValues values = await ReconcileAndReadAsync();

        Assert.That(values.GetValue(BiomeType.Arid, SustenanceResource.Hunt), Is.EqualTo(ScaledAmount.FromWhole(42)), "compounding would give 43.2");
    }

    private static UpsertTechnologyDto BuildTechnology(string code, params UpsertTechnologyYieldModifierGrantDto[] grants)
    {
        return new UpsertTechnologyDto
        {
            Code = code,
            DisplayName = code,
            Era = TechnologyEra.Stone,
            DirectedRequired = 100,
            YieldModifierGrants = grants
        };
    }

    private static UpsertTechnologyYieldModifierGrantDto Grant(TileResource resource, BiomeType? biome)
    {
        return new UpsertTechnologyYieldModifierGrantDto { Resource = resource, BiomeTypeId = biome, PercentValue = _GRANT_PERCENT };
    }

    private static Player BuildPlayer()
    {
        return new Player
        {
            GameId = _GAME_ID,
            RulerTitle = Player.DEFAULT_RULER_TITLE,
            RulerName = "Tester",
            FactionName = "Testers",
            PeopleName = "Test People",
            Demonym = "Testian",
            Language = "Testish",
            RulerPortraitPath = "/portraits/01_western_king.png",
            Status = PlayerStatus.Active
        };
    }

    /// <summary>
    /// A biome with the given sustenance values, in whole numbers, and no Fish.
    /// </summary>
    private static CampaignBiome BuildBiome(BiomeType biomeType, string name, int? forage, int? hunt, int? fodder = null)
    {
        return new CampaignBiome
        {
            BiomeTypeId = biomeType,
            Name = name,
            MovementCost = 1m,
            IsTraversable = true,
            MapEditorHtmlColor = "#fcfda4",
            RegenerationPercent = 0.15m,
            BaseForageValue = forage is null ? null : ScaledAmount.FromWhole(forage.Value).RawValue,
            BaseHuntValue = hunt is null ? null : ScaledAmount.FromWhole(hunt.Value).RawValue,
            BaseFishValue = null,
            BaseFodderValue = fodder is null ? null : ScaledAmount.FromWhole(fodder.Value).RawValue
        };
    }

    /// <summary>
    /// Marks one Technology as Discovered for the Player, which is the only state the reconcile reads.
    /// </summary>
    private async Task DiscoverAsync(string technologyCode)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int technologyId = await context.Technologies
            .Where(technology => technology.Code == technologyCode)
            .Select(technology => technology.Id)
            .SingleAsync();

        context.PlayerTechnologies.Add(new PlayerTechnology
        {
            PlayerId = _playerId,
            TechnologyId = technologyId,
            GameId = _GAME_ID,
            Status = TechnologyStatus.Discovered,
            DirectedRequired = 100,
            DirectedPoints = 0,
            ExperiencePoints = 0,
            DiffusionPoints = 0
        });

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Runs the reconcile, commits it the way a real caller does, and reads the Player's effective values back.
    /// </summary>
    private async Task<PlayerYieldValues> ReconcileAndReadAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        await _service.ReconcileAsync(context, _GAME_ID, _playerId, CancellationToken.None);

        await context.SaveChangesAsync();

        return await _reader.GetValuesAsync(context, _playerId);
    }
}
