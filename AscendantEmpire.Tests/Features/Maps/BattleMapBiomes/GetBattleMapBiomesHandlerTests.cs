using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;
using AscendantEmpire.Application.Features.Maps.BattleMapBiomes.Classes;
using AscendantEmpire.Application.Features.Maps.BattleMapBiomes.Handlers;
using AscendantEmpire.BackendContracts.BattleMapBiomes;

using Microsoft.Extensions.Logging.Abstractions;

namespace AscendantEmpire.Tests.Features.Maps.BattleMapBiomes;

/// <summary>
/// Tests the Battle Map Biome catalogue read.
/// </summary>
/// <remarks>
/// In-memory: the handler is a plain projection with no database-specific behaviour.
/// </remarks>
[TestFixture]
internal class GetBattleMapBiomesHandlerTests : InMemoryTestBase
{
    private AscendantEmpireContext _context = null!;
    private GetBattleMapBiomesHandler _handler = null!;

    [SetUp]
    public async Task SetUpHandler()
    {
        _context = await DbFactory.CreateDbContextAsync();
        _handler = new GetBattleMapBiomesHandler(_context);
    }

    [TearDown]
    public void DisposeContext()
    {
        _context?.Dispose();
    }

    [Test, Description("Every seeded row comes back with its name, colour and icon, so the Battle Map can draw any tile the generator places.")]
    public async Task ShouldReturnEverySeededRow()
    {
        IReadOnlyCollection<UpsertBattleMapBiomeDto> seeded = BattleMapBiomeSeedData.Build();
        await new UpsertBattleMapBiomesHandler(new NullLogger<UpsertBattleMapBiomesHandler>(), _context).Handle(new UpsertBattleMapBiomesRequest(seeded), CancellationToken.None);

        ServiceResultBase.ServiceResult<IReadOnlyCollection<DTBattleMapBiome>> result = await _handler.Handle(new GetBattleMapBiomesRequest(), CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True);
            Assert.That(
                result.SuccessValue!.Select(biome => (biome.BattleMapBiomeType, biome.Name, biome.MapEditorHtmlColor, biome.MapEditorIcon)),
                Is.EquivalentTo(seeded.Select(row => (row.BattleMapBiomeType, row.Name, row.MapEditorHtmlColor, row.MapEditorIcon))));
        }
    }

    [Test, Description("The rows come back in type order, so the plain families lead and each family's sub-biomes stay together.")]
    public async Task ShouldReturnRowsInTypeOrder()
    {
        await new UpsertBattleMapBiomesHandler(new NullLogger<UpsertBattleMapBiomesHandler>(), _context).Handle(new UpsertBattleMapBiomesRequest(BattleMapBiomeSeedData.Build()), CancellationToken.None);

        ServiceResultBase.ServiceResult<IReadOnlyCollection<DTBattleMapBiome>> result = await _handler.Handle(new GetBattleMapBiomesRequest(), CancellationToken.None);

        Assert.That(result.SuccessValue!.Select(biome => biome.BattleMapBiomeType), Is.Ordered);
    }
}
