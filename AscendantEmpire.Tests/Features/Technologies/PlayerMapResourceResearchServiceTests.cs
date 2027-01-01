using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Technologies.Services;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Maps.MapResources;
using AscendantEmpire.Domain.Entities.Technologies;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Technologies;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AscendantEmpire.Tests.Features.Technologies;

/// <summary>
/// Tests for <see cref="PlayerMapResourceResearchService"/>: that a Player holds the research, unlocks and likelihood modifiers their discovered technologies grant.
/// </summary>
/// <remarks>
/// On the in-memory tier: the service is LINQ reads and tracked writes. It never saves, so the test commits on its behalf.
/// </remarks>
[TestFixture]
internal class PlayerMapResourceResearchServiceTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 2;
    private const int _TECHNOLOGY_ID = 3;
    private const int _TYPE_ID = 4;
    private const int _EARLIER_ROUND = 2;
    private const int _CURRENT_ROUND = 5;

    /// <summary>What the Player's row for the type says before the reconcile.</summary>
    public enum KnowledgeBefore
    {
        None,
        SeenOnly,
        Researched
    }

    [Test, Description("A granted type is researched only once its technology is discovered, whether or not the Player already has a row for it, and an earlier Round is kept.")]
    public async Task ShouldResearchGrantedTypesOnlyOnceDiscoveredAsync([Values] bool isDiscovered, [Values] KnowledgeBefore before)
    {
        await SeedAsync(isDiscovered, before);

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            var service = new PlayerMapResourceResearchService(NullLogger<PlayerMapResourceResearchService>.Instance);

            await service.ReconcileAsync(context, _GAME_ID, _PLAYER_ID, _CURRENT_ROUND, CancellationToken.None);
            await context.SaveChangesAsync();
        }

        await using AscendantEmpireContext readContext = await DbFactory.CreateDbContextAsync();
        List<int?> researchedOnRounds = await readContext.PlayerMapResourceTypeKnowledge.Select(knowledge => knowledge.ResearchedOnRound).ToListAsync();

        int?[] expected = (isDiscovered, before) switch
        {
            (_, KnowledgeBefore.Researched) => [_EARLIER_ROUND],
            (true, _) => [_CURRENT_ROUND],
            (false, KnowledgeBefore.SeenOnly) => [null],
            _ => []
        };

        Assert.That(researchedOnRounds, Is.EqualTo(expected));
    }

    [Test, Description("A discovered technology's unlocks and likelihood modifiers are held once each, a retuned grant replaces what is held, and a withdrawn one is taken away.")]
    public async Task ShouldKeepDiscoveryGrantsInLineWithTheCatalogueAsync([Values] bool isDiscovered)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        var service = new PlayerMapResourceResearchService(NullLogger<PlayerMapResourceResearchService>.Instance);

        var typeUnlock = new TechnologyMapResourceUnlockGrant { TechnologyId = _TECHNOLOGY_ID, MapResourceTypeId = _TYPE_ID };
        var layerUnlock = new TechnologyMapResourceUnlockGrant { TechnologyId = _TECHNOLOGY_ID, MapResourceTypeId = _TYPE_ID, LayerNumber = 2 };
        var typeLikelihood = new TechnologyMapResourceDiscoveryGrant { TechnologyId = _TECHNOLOGY_ID, MapResourceTypeId = _TYPE_ID, FlatValue = 50 };
        var categoryLikelihood = new TechnologyMapResourceDiscoveryGrant { TechnologyId = _TECHNOLOGY_ID, MapResourceCategoryId = 1, PercentValue = 50 };

        context.AddRange(typeUnlock, layerUnlock, typeLikelihood, categoryLikelihood);
        context.PlayerTechnologies.Add(new PlayerTechnology
        {
            GameId = _GAME_ID,
            PlayerId = _PLAYER_ID,
            TechnologyId = _TECHNOLOGY_ID,
            Status = isDiscovered ? TechnologyStatus.Discovered : TechnologyStatus.Available
        });
        await context.SaveChangesAsync();

        await AssertHeldAsync([(MapResourceSwitchKind.Discovery, null), (MapResourceSwitchKind.SurveyLayer, 2)], [(_TYPE_ID, null, 50, 0), (null, 1, 0, 50)]);

        categoryLikelihood.PercentValue = 80;
        await context.SaveChangesAsync();

        await AssertHeldAsync([(MapResourceSwitchKind.Discovery, null), (MapResourceSwitchKind.SurveyLayer, 2)], [(_TYPE_ID, null, 50, 0), (null, 1, 0, 80)]);

        context.RemoveRange(typeUnlock, typeLikelihood);
        await context.SaveChangesAsync();

        await AssertHeldAsync([(MapResourceSwitchKind.SurveyLayer, 2)], [(null, 1, 0, 80)]);

        async Task AssertHeldAsync((MapResourceSwitchKind, int?)[] switches, (int?, int?, long, long)[] modifiers)
        {
            await service.ReconcileAsync(context, _GAME_ID, _PLAYER_ID, _CURRENT_ROUND, CancellationToken.None);
            await context.SaveChangesAsync();

            await using AscendantEmpireContext readContext = await DbFactory.CreateDbContextAsync();
            List<PlayerMapResourceSwitch> heldSwitches = await readContext.PlayerMapResourceSwitches.Where(row => row.IsEnabled).ToListAsync();
            List<PlayerMapResourceModifier> heldModifiers = await readContext.PlayerMapResourceModifiers.Where(row => row.Target == MapResourceModifierTarget.DiscoveryLikelihood).ToListAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(heldSwitches.Select(row => (row.Kind, row.LayerNumber)), Is.EquivalentTo(isDiscovered ? switches : []));
                Assert.That(
                    heldModifiers.Select(row => (row.MapResourceTypeId, row.MapResourceCategoryId, row.FlatValue, row.PercentValue)),
                    Is.EquivalentTo(isDiscovered ? modifiers : []));
            }
        }
    }

    private async Task SeedAsync(bool isDiscovered, KnowledgeBefore before)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.MapResourceTypes.Add(new MapResourceType { Id = _TYPE_ID, Code = "TestType", DisplayName = "Test Type", MapResourceCategoryId = 1, RequiresResearchToExtract = true });

        context.TechnologyGrants.Add(new TechnologyGrant
        {
            TechnologyId = _TECHNOLOGY_ID,
            TargetType = TechnologyGrantTargetType.MapResourceType,
            TargetId = _TYPE_ID,
            GrantEffect = TechnologyGrantEffect.Unlock
        });

        context.PlayerTechnologies.Add(new PlayerTechnology
        {
            GameId = _GAME_ID,
            PlayerId = _PLAYER_ID,
            TechnologyId = _TECHNOLOGY_ID,
            Status = isDiscovered ? TechnologyStatus.Discovered : TechnologyStatus.Available
        });

        if (before != KnowledgeBefore.None)
        {
            context.PlayerMapResourceTypeKnowledge.Add(new PlayerMapResourceTypeKnowledge
            {
                GameId = _GAME_ID,
                PlayerId = _PLAYER_ID,
                MapResourceTypeId = _TYPE_ID,
                FirstSeenOnRound = 1,
                ResearchedOnRound = before == KnowledgeBefore.Researched ? _EARLIER_ROUND : null
            });
        }

        await context.SaveChangesAsync();
    }
}
