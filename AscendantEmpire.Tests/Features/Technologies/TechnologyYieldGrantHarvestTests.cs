using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.Biomes.Classes;
using AscendantEmpire.Application.Features.Maps.Biomes.Services;
using AscendantEmpire.Application.Features.Settlements.Classes;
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
/// End-to-end tests that discovering a Technology with material yield grants raises what a Settlement harvests.
/// </summary>
/// <remarks>
/// <para>
/// The Technology goes through the real upsert, the discovery reconciler and the yield reader, and the result through the harvest's own per-tile calculator.
/// How the harvest walks a territory and banks the take is pinned separately in <c>HarvestSettlementTerritoryTests</c>.
/// </para>
/// <para>
/// The Technology and the biome are authored here rather than taken from the seed data, so rebalancing the catalogue cannot fail a test of the mechanism.
/// </para>
/// <para>
/// On the in-memory tier: nothing here depends on SQL behaviour.
/// </para>
/// </remarks>
[TestFixture]
internal class TechnologyYieldGrantHarvestTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    // A tile worked by its whole requirement, so the take is the full yield.
    private const int _FULL_CREW = 30;
    private const string _TECHNOLOGY_CODE = "Test.MaterialYield";

    private readonly PlayerTechnologyYieldModifierService _reconciler = new(NullLogger<PlayerTechnologyYieldModifierService>.Instance);

    private readonly PlayerYieldValueReader _reader = new();

    private int _playerId;
    private int _technologyId;

    [SetUp]
    public async Task SeedTechnologyAndPlayerAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.CampaignBiomes.Add(new CampaignBiome
        {
            BiomeTypeId = BiomeType.Tundra,
            Name = "Tundra",
            MovementCost = 1m,
            IsTraversable = true,
            MapEditorHtmlColor = "#808080",
            BaseWoodValue = ScaledAmount.FromWhole(3).RawValue,
            BaseStoneValue = ScaledAmount.FromWhole(2).RawValue,
            BaseBoneValue = ScaledAmount.FromWhole(4).RawValue
        });

        var technology = new UpsertTechnologyDto
        {
            Code = _TECHNOLOGY_CODE,
            DisplayName = "Material Yield",
            Era = TechnologyEra.Stone,
            DirectedRequired = 1,
            YieldModifierGrants =
            [
                new UpsertTechnologyYieldModifierGrantDto { Resource = TileResource.Wood, PercentValue = 900 },
                new UpsertTechnologyYieldModifierGrantDto { Resource = TileResource.Stone, PercentValue = 900 },
                new UpsertTechnologyYieldModifierGrantDto { Resource = TileResource.Bone, PercentValue = 900 }
            ]
        };

        ServiceResultBase result = await new UpsertTechnologiesHandler(new NullLogger<UpsertTechnologiesHandler>(), context)
            .Handle(new UpsertTechnologiesRequest([technology]), CancellationToken.None);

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
        _technologyId = await context.Technologies.Where(stored => stored.Code == _TECHNOLOGY_CODE).Select(stored => stored.Id).SingleAsync();
    }

    [TestCase(MaterialResource.Wood, 3, Description = "Wood is harvested at the biome's base while the granting Technology is undiscovered.")]
    [TestCase(MaterialResource.Stone, 2, Description = "Stone is harvested at the biome's base while the granting Technology is undiscovered.")]
    [TestCase(MaterialResource.Bone, 4, Description = "Bone is harvested at the biome's base while the granting Technology is undiscovered.")]
    public async Task ShouldHarvestTheBaseYieldWhenTheTechnologyIsNotDiscovered(MaterialResource resource, int expectedWhole)
    {
        await SetStatusAsync(TechnologyStatus.Available);

        ScaledAmount take = await TakeAfterReconcileAsync(resource);

        Assert.That(take, Is.EqualTo(ScaledAmount.FromWhole(expectedWhole)));
    }

    [TestCase(MaterialResource.Wood, 30, Description = "A +900% Wood grant reaches the harvest as ten times the base once discovered.")]
    [TestCase(MaterialResource.Stone, 20, Description = "A +900% Stone grant reaches the harvest as ten times the base once discovered.")]
    [TestCase(MaterialResource.Bone, 40, Description = "A +900% Bone grant reaches the harvest as ten times the base once discovered.")]
    public async Task ShouldHarvestTheRaisedYieldWhenTheTechnologyIsDiscovered(MaterialResource resource, int expectedWhole)
    {
        await SetStatusAsync(TechnologyStatus.Discovered);

        ScaledAmount take = await TakeAfterReconcileAsync(resource);

        Assert.That(take, Is.EqualTo(ScaledAmount.FromWhole(expectedWhole)));
    }

    /// <summary>
    /// Reconciles the Player, reads their yields, and works out what one tile gives a Settlement of the material.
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

        return SettlementHarvestCalculator.CalculateTake(values.GetValue(BiomeType.Tundra, resource), workers: _FULL_CREW, requirement: _FULL_CREW);
    }

    private async Task SetStatusAsync(TechnologyStatus status)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerTechnologies.Add(new PlayerTechnology
        {
            PlayerId = _playerId,
            TechnologyId = _technologyId,
            GameId = _GAME_ID,
            Status = status,
            DirectedRequired = 1,
            DirectedPoints = 0,
            ExperiencePoints = 0,
            DiffusionPoints = 0
        });

        await context.SaveChangesAsync();
    }
}
