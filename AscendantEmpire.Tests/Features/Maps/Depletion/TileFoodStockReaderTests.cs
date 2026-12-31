using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.Depletion.Classes;
using AscendantEmpire.Application.Features.Maps.Depletion.Services;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Maps.MapResources;

namespace AscendantEmpire.Tests.Features.Maps.Depletion;

/// <summary>
/// Tests for <see cref="TileFoodStockReader"/>: which patches a Force really eats from, and so which the support forecast counts.
/// </summary>
/// <remarks>On the in-memory tier, since the reader is LINQ reads only.</remarks>
[TestFixture]
internal class TileFoodStockReaderTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 2;
    private const int _TILE_ID = 3;
    private const int _TYPE_ID = 4;

    [Test, Description("A patch is food unless its type requires research the Player has not done.")]
    public async Task ShouldOfferAPatchOnlyWhenItsResearchIsDoneAsync([Values] bool requiresResearch, [Values] bool isResearched)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.MapResourceTypes.Add(new MapResourceType
        {
            Id = _TYPE_ID,
            Code = "TestType",
            DisplayName = "Test Type",
            MapResourceCategoryId = 1,
            RequiresResearchToExtract = requiresResearch,
            Yields = [new MapResourceTypeYield { AssetId = 1, AmountPerUnit = 1_000, IsEnabledByDefault = true }]
        });

        context.MapResourceInstances.Add(new MapResourceInstance { GameId = _GAME_ID, CampaignMapId = _TILE_ID, MapResourceTypeId = _TYPE_ID, Slot = 1, Quantity = 1_000 });

        // A row with no research stands for a type the Player has only seen, which must not count as researched.
        context.PlayerMapResourceTypeKnowledge.Add(new PlayerMapResourceTypeKnowledge
        {
            GameId = _GAME_ID,
            PlayerId = _PLAYER_ID,
            MapResourceTypeId = _TYPE_ID,
            FirstSeenOnRound = 1,
            ResearchedOnRound = isResearched ? 1 : null
        });

        await context.SaveChangesAsync();

        IReadOnlyDictionary<int, IReadOnlyCollection<TileMapResourceStock>> stocks = await new TileFoodStockReader().GetStocksAsync(context, _GAME_ID, _PLAYER_ID, [_TILE_ID]);

        Assert.That(stocks.ContainsKey(_TILE_ID), Is.EqualTo(!requiresResearch || isResearched));
    }
}
