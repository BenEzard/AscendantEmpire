using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Game.Handlers;
using AscendantEmpire.Application.Features.Game.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.Games;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Tests.Features.Game.Services;

/// <summary>
/// Integration tests for the Starting Resources step of game setup: each Player's Settler is given a cargo bank of Forage proportionate to its own size, and
/// nothing else is.
/// </summary>
/// <remarks>
/// <para>
/// Runs at the SqlServer tier because <c>SetupGameAsync</c> generates the campaign map with raw SQL.
/// </para>
/// <para>
/// Every expected amount is derived from the organisation tag's authored <c>UnledDefaultSize</c>, read back out of the database, rather than written as a
/// literal. The service multiplies the authored size, so a test carrying the shipped figures would pin the seed instead of the arithmetic - and this
/// fixture's catalogue seeds a Settler of 200 rather than the 250 the levels were chosen around.
/// </para>
/// </remarks>
internal sealed class StartingResourcesTests : GameSqlServerTestBase
{
    private SetupGameRequest BuildRequest(int numberOfPlayers, StartingResources startingResources)
    {
        return new SetupGameRequest(
            GalleryMapId: _galleryIndexId,
            GameName: "Starting Resources Game",
            NumberOfPlayers: numberOfPlayers,
            BattleMapSize: 50,
            GenerationSeed: null,
            StartingResources: startingResources);
    }

    [TestCase(StartingResources.Low, 1, Description = "Low gives each Settler its own number in Forage, taken from the organisation tag rather than a figure fixed in code.")]
    [TestCase(StartingResources.Medium, 2, Description = "Medium is two thirds of what a Settler can carry, so the level reads as a fraction of its hold.")]
    [TestCase(StartingResources.High, 3, Description = "High fills a Settler's hold exactly, which is what the levels were re-priced against once the credit became bounded.")]
    public async Task EverySettlerIsCreditedTheForageItsLevelAllowsAsync(StartingResources startingResources, int expectedMultiplier)
    {
        await SeedGameAsync(mapWidth: 2, mapHeight: 2, numberOfPlayers: 2);

        ServiceResultBase.ServiceResult<int> result = await _service.SetupGameAsync(BuildRequest(numberOfPlayers: 2, startingResources), CancellationToken.None);
        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        int gameId = result.SuccessValue;

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        int settlerSize = await ReadSettlerSizeAsync(verify);
        int forageAssetId = await verify.Assets.Where(a => a.Code == GameSetupService.FORAGE_ASSET_CODE).Select(a => a.Id).SingleAsync();
        long expectedRawQuantity = ScaledAmount.FromWhole((long)settlerSize * expectedMultiplier).RawValue;

        List<int> settlerUnitIds = await ReadSettlerUnitIdsAsync(verify, gameId);

        List<AssetBank> banks = await verify.AssetBanks
            .Include(bank => bank.Balances)
            .Where(bank => bank.UnitInstanceId != null && settlerUnitIds.Contains(bank.UnitInstanceId.Value))
            .ToListAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(settlerUnitIds, Has.Count.EqualTo(2), "one Settler per Player, so the credit is proved for each of them rather than for one");
            Assert.That(banks, Has.Count.EqualTo(2), "a bank each, so nobody shares one and nobody misses out");

            foreach (AssetBank bank in banks)
            {
                Assert.That(bank.Kind, Is.EqualTo(AssetBankKind.Unit), "cargo, so it stays out of Empire totals and Empire-wide spending");
                Assert.That(bank.Balances, Has.Count.EqualTo(1), "Forage and nothing else");
                Assert.That(bank.Balances.Single().AssetId, Is.EqualTo(forageAssetId));
                Assert.That(bank.Balances.Single().Quantity, Is.EqualTo(expectedRawQuantity));
                Assert.That(bank.Balances.Single().ReservedQuantity, Is.Zero, "a head start is working stock, not a strategic reserve");
            }
        }
    }

    [Test, Description("None leaves the Settlers with no bank at all rather than an empty one.")]
    public async Task NoneLeavesEverySettlerWithNoBankAsync()
    {
        await SeedGameAsync(mapWidth: 2, mapHeight: 2, numberOfPlayers: 2);

        ServiceResultBase.ServiceResult<int> result = await _service.SetupGameAsync(
            BuildRequest(numberOfPlayers: 2, StartingResources.None),
            CancellationToken.None);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        List<int> unitIds = await verify.UnitInstances.Where(unit => unit.GameId == result.SuccessValue).Select(unit => unit.Id).ToListAsync();

        bool anyBank = await verify.AssetBanks.AnyAsync(bank => bank.UnitInstanceId != null && unitIds.Contains(bank.UnitInstanceId.Value));

        Assert.That(anyBank, Is.False);
    }

    [Test, Description("Only the Settler is provisioned, so the Scout carries nothing however generous the level.")]
    public async Task TheScoutIsNeverGivenCargoAsync()
    {
        await SeedGameAsync(mapWidth: 2, mapHeight: 2, numberOfPlayers: 2);

        ServiceResultBase.ServiceResult<int> result = await _service.SetupGameAsync(
            BuildRequest(numberOfPlayers: 2, StartingResources.High),
            CancellationToken.None);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        int scoutTemplateId = await verify.UnitTemplates.Where(template => template.Code == "SCOUT").Select(template => template.Id).SingleAsync();

        List<int> scoutUnitIds = await verify.UnitInstances
            .Where(unit => unit.GameId == result.SuccessValue && unit.UnitTemplateId == scoutTemplateId)
            .Select(unit => unit.Id)
            .ToListAsync();

        bool anyScoutBank = await verify.AssetBanks.AnyAsync(bank => bank.UnitInstanceId != null && scoutUnitIds.Contains(bank.UnitInstanceId.Value));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(scoutUnitIds, Has.Count.EqualTo(2), "a Scout each, so the assertion below has something to be false about");
            Assert.That(anyScoutBank, Is.False);
        }
    }

    /// <summary>The Settler's authored spawn size, which every expected amount is a multiple of.</summary>
    private static async Task<int> ReadSettlerSizeAsync(AscendantEmpireContext context)
    {
        int settlerTemplateId = await context.UnitTemplates
            .Where(template => template.Code == GameSetupService.SETTLER_TEMPLATE_CODE)
            .Select(template => template.Id)
            .SingleAsync();

        int? settlerSize = await context.CompiledUnitTemplates
            .Where(compiled => compiled.UnitTemplateId == settlerTemplateId)
            .Select(compiled => compiled.OrganisationTag!.UnledDefaultSize)
            .SingleAsync();

        Assert.That(settlerSize, Is.Not.Null, "the fixture's catalogue authors a default size, which game setup refuses to run without");

        return settlerSize!.Value;
    }

    private static async Task<List<int>> ReadSettlerUnitIdsAsync(AscendantEmpireContext context, int gameId)
    {
        int settlerTemplateId = await context.UnitTemplates
            .Where(template => template.Code == GameSetupService.SETTLER_TEMPLATE_CODE)
            .Select(template => template.Id)
            .SingleAsync();

        return await context.UnitInstances
            .Where(unit => unit.GameId == gameId && unit.UnitTemplateId == settlerTemplateId)
            .Select(unit => unit.Id)
            .ToListAsync();
    }
}
