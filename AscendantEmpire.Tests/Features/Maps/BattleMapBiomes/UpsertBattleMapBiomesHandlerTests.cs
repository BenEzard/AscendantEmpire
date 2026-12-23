using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;
using AscendantEmpire.Application.Features.Maps.BattleMapBiomes.Handlers;
using AscendantEmpire.BackendContracts.BattleMapBiomes;
using AscendantEmpire.Domain.Entities.Maps.BattleMaps;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.Extensions.Logging.Abstractions;

namespace AscendantEmpire.Tests.Features.Maps.BattleMapBiomes;

/// <summary>
/// Tests how the Battle Map Biome upsert matches existing rows and what it writes.
/// </summary>
/// <remarks>
/// In-memory: the handler sticks to LINQ, <c>Add</c> and <c>SaveChanges</c>, and no rule here depends on a database constraint.
/// </remarks>
[TestFixture]
internal class UpsertBattleMapBiomesHandlerTests : InMemoryTestBase
{
    private AscendantEmpireContext _context = null!;
    private UpsertBattleMapBiomesHandler _handler = null!;

    [SetUp]
    public async Task SetUpHandler()
    {
        _context = await DbFactory.CreateDbContextAsync();
        _handler = new UpsertBattleMapBiomesHandler(new NullLogger<UpsertBattleMapBiomesHandler>(), _context);
    }

    [TearDown]
    public void DisposeContext()
    {
        _context?.Dispose();
    }

    [Test, Description("An empty request is refused, because a caller asking to upsert nothing has made a mistake.")]
    public async Task ShouldRefuseWhenNoBiomesAreProvided()
    {
        ServiceResultBase result = await _handler.Handle(new UpsertBattleMapBiomesRequest([]), CancellationToken.None);

        Assert.That(result.HasSucceeded, Is.False);
    }

    [Test, Description("A request repeating a type is refused with the type named, rather than writing whichever row came last.")]
    public async Task ShouldRefuseWhenTheRequestRepeatsAType()
    {
        ServiceResultBase result = await _handler.Handle(
            new UpsertBattleMapBiomesRequest([Biome(BattleMapBiomeType.Marsh, "Marsh"), Biome(BattleMapBiomeType.Marsh, "Swamp")]),
            CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.Contains(nameof(BattleMapBiomeType.Marsh)));
        }
    }

    [Test, Description("A first run inserts the whole real catalogue, so seeding an empty table fills it.")]
    public async Task ShouldInsertTheRealSeedDataOnTheFirstRun()
    {
        await UpsertAsync(BattleMapBiomeSeedData.Build());

        Assert.That(_context.BattleMapBiomes.Count(), Is.EqualTo(BattleMapBiomeSeedData.Build().Count));
    }

    [Test, Description("A row already present is updated in place rather than duplicated, including clearing its icon.")]
    public async Task ShouldUpdateAChangedRowInPlace()
    {
        await UpsertAsync([Biome(BattleMapBiomeType.Marsh, "Marsh", "#6f9a6a", "Reeds")]);
        await UpsertAsync([Biome(BattleMapBiomeType.Marsh, "Swamp", "#123456", null)]);

        BattleMapBiome stored = _context.BattleMapBiomes.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(stored.Name, Is.EqualTo("Swamp"));
            Assert.That(stored.MapEditorHtmlColor, Is.EqualTo("#123456"));
            Assert.That(stored.MapEditorIcon, Is.Null);
        }
    }

    [Test, Description("Re-running the real seed data leaves the row count unchanged, which is what makes re-seeding a no-op.")]
    public async Task ShouldConvergeWhenTheRealSeedDataRunsTwice()
    {
        await UpsertAsync(BattleMapBiomeSeedData.Build());
        await UpsertAsync(BattleMapBiomeSeedData.Build());

        Assert.That(_context.BattleMapBiomes.Count(), Is.EqualTo(BattleMapBiomeSeedData.Build().Count));
    }

    private static UpsertBattleMapBiomeDto Biome(BattleMapBiomeType type, string name, string colour = "#000000", string? icon = null)
    {
        return new UpsertBattleMapBiomeDto { BattleMapBiomeType = type, Name = name, MapEditorHtmlColor = colour, MapEditorIcon = icon };
    }

    private async Task UpsertAsync(IReadOnlyCollection<UpsertBattleMapBiomeDto> biomes)
    {
        ServiceResultBase result = await _handler.Handle(new UpsertBattleMapBiomesRequest(biomes), CancellationToken.None);

        Assert.That(result.HasSucceeded, Is.True, string.Join("; ", result.Errors));
    }
}
