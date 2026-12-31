using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Technologies.Services;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Maps.MapResources;
using AscendantEmpire.Domain.Entities.Technologies;
using AscendantEmpire.Domain.Enums.Technologies;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AscendantEmpire.Tests.Features.Technologies;

/// <summary>
/// Tests for <see cref="PlayerMapResourceResearchService"/>: that a Player's discovered technologies research the MapResourceTypes they grant.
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
