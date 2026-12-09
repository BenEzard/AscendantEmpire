using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;
using AscendantEmpire.Application.Features.Maps.Biomes.Classes;
using AscendantEmpire.Application.Features.Maps.Biomes.Services;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Features.Technologies.Handlers;
using AscendantEmpire.Application.Features.Technologies.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.Technologies;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Technologies;
using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Technologies;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AscendantEmpire.Tests.Features.Technologies;

/// <summary>
/// End-to-end tests that the real <c>PrimitiveCrafting1</c> seed entry lifts a Player's material yield tenfold, from the seeded tenth of what the land holds to all of it.
/// </summary>
/// <remarks>
/// <para>
/// The seeded technology goes through the real upsert, the discovery reconciler and the yield reader, against the real seeded Tundra biome (Stone 2), and the result
/// through the harvest's own per-tile calculator. How the harvest walks a territory and banks the take is pinned separately in <c>HarvestSettlementTerritoryTests</c>.
/// </para>
/// <para>
/// On the in-memory tier: nothing here depends on SQL behaviour.
/// </para>
/// </remarks>
[TestFixture]
internal class PrimitiveCraftingYieldTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _CIVILIANS = 100;

    private readonly PlayerTechnologyYieldModifierService _reconciler = new(NullLogger<PlayerTechnologyYieldModifierService>.Instance);

    private readonly PlayerYieldValueReader _reader = new();

    private int _playerId;
    private int _primitiveCraftingId;

    [SetUp]
    public async Task SeedCatalogueAndPlayerAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        await SeedExperienceTypesAsync(context);

        context.CampaignBiomes.Add(SeededBiomes.Build(BiomeType.Tundra));

        UpsertTechnologyDto primitiveCrafting = TechnologySeedData.Build().Single(technology => technology.Code == "PrimitiveCrafting1");

        ServiceResultBase result = await new UpsertTechnologiesHandler(new NullLogger<UpsertTechnologiesHandler>(), context)
            .Handle(new UpsertTechnologiesRequest([primitiveCrafting]), CancellationToken.None);

        Assert.That(result.HasSucceeded, Is.True, string.Join("; ", result.Errors));

        var player = new Player
        {
            GameId = _GAME_ID,
            RulerTitle = Player.DEFAULT_RULER_TITLE,
            RulerName = "Tester",
            FactionName = "Testers",
            PeopleName = "Tester People",
            Demonym = "Testerian",
            Language = "Testerish",
            RulerPortraitPath = "/portraits/01_western_king.png",
            Status = PlayerStatus.Active
        };

        context.Players.Add(player);
        await context.SaveChangesAsync();

        _playerId = player.Id;
        _primitiveCraftingId = await context.Technologies.Where(technology => technology.Code == "PrimitiveCrafting1").Select(technology => technology.Id).SingleAsync();
    }

    [Test, Description("Before PrimitiveCrafting1 a Settlement on Tundra takes 2 Stone a Round, the barely-gathering phase the design wants.")]
    public async Task ShouldBankTwoStoneWhenPrimitiveCrafting1IsNotDiscovered()
    {
        await SetStatusAsync(TechnologyStatus.Available);

        ScaledAmount take = await TakeAfterReconcileAsync(MaterialResource.Stone);

        Assert.That(take, Is.EqualTo(ScaledAmount.FromWhole(2)));
    }

    [Test, Description("Discovering PrimitiveCrafting1 lifts Tundra Stone to 20, which is the acceleration the technology exists for.")]
    public async Task ShouldBankTwentyStoneWhenPrimitiveCrafting1IsDiscovered()
    {
        await SetStatusAsync(TechnologyStatus.Discovered);

        ScaledAmount take = await TakeAfterReconcileAsync(MaterialResource.Stone);

        Assert.That(take, Is.EqualTo(ScaledAmount.FromWhole(20)));
    }

    [TestCase(MaterialResource.Wood, 30, Description = "PrimitiveCrafting1 lifts Tundra Wood from 3 to 30, as well as Stone.")]
    [TestCase(MaterialResource.Bone, 20, Description = "PrimitiveCrafting1 lifts Tundra Bone from 2 to 20, as well as Stone.")]
    public async Task ShouldRaiseWoodAndBoneTooWhenPrimitiveCrafting1IsDiscovered(MaterialResource resource, int expectedWhole)
    {
        await SetStatusAsync(TechnologyStatus.Discovered);

        ScaledAmount take = await TakeAfterReconcileAsync(resource);

        Assert.That(take, Is.EqualTo(ScaledAmount.FromWhole(expectedWhole)));
    }

    /// <summary>
    /// Reconciles the Player, reads their yields, and works out what one Tundra tile gives a Settlement of the material.
    /// </summary>
    private async Task<ScaledAmount> TakeAfterReconcileAsync(MaterialResource resource)
    {
        await using (AscendantEmpireContext reconcile = await DbFactory.CreateDbContextAsync())
        {
            await _reconciler.ReconcileAsync(reconcile, _GAME_ID, _playerId, CancellationToken.None);
            await reconcile.SaveChangesAsync();
        }

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        PlayerYieldValues values = await _reader.GetValuesAsync(context, _playerId);

        return SettlementHarvestCalculator.CalculateMaterialTake(values.GetValue(BiomeType.Tundra, resource), _CIVILIANS);
    }

    private async Task SetStatusAsync(TechnologyStatus status)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerTechnologies.Add(new PlayerTechnology
        {
            PlayerId = _playerId,
            TechnologyId = _primitiveCraftingId,
            GameId = _GAME_ID,
            Status = status,
            ExperienceRequired = 3,
            DirectedPoints = 0,
            ExperiencePoints = 0,
            DiffusionPoints = 0
        });

        await context.SaveChangesAsync();
    }

    private static async Task SeedExperienceTypesAsync(AscendantEmpireContext context)
    {
        ServiceResultBase result = await new UpsertExperienceTypesHandler(new NullLogger<UpsertExperienceTypesHandler>(), context)
            .Handle(new UpsertExperienceTypesRequest(ExperienceTypeSeedData.Build()), CancellationToken.None);

        Assert.That(result.HasSucceeded, Is.True, string.Join("; ", result.Errors));
    }
}
