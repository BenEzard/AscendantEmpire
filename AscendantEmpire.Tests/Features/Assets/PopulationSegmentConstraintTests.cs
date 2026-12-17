using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Game.Handlers;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Enums.Assets;

using Microsoft.EntityFrameworkCore;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Assets;

/// <summary>
/// Tests that the database enforces the rules on <c>assets.PopulationSegment</c>: one row per bank, asset, nationality and control round, and no negative count.
/// </summary>
/// <remarks>
/// Containerised because the constraints themselves are under test, which the in-memory provider cannot reproduce. The unique index must stay unfiltered: SQL
/// Server's convention would otherwise filter out NULL rounds and let a bank hold two Civilians rows of one nationality.
/// </remarks>
[TestFixture]
internal class PopulationSegmentConstraintTests : GameSqlServerTestBase
{
    private const string _CIVILIANS_CODE = "Society.Population.MyPeople.Civilians";
    private const string _SLAVES_CODE = "Society.ForeignPopulation.Subjugated.Slaves";

    private int _assetBankId;
    private int _playerId;

    [SetUp]
    public async Task SetUpAsync()
    {
        await SeedGameAsync(2, 2, 2);

        SetupGameRequest request = new(GalleryMapId: _galleryIndexId, GameName: "Segments", NumberOfPlayers: _numberOfPlayers, BattleMapSize: 50, GenerationSeed: null);
        ServiceResult<int> setUp = await _service.SetupGameAsync(request, CancellationToken.None);

        Assert.That(setUp.HasSucceeded, Is.True, () => string.Join("; ", setUp.Errors));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var unit = await context.UnitInstances.Where(u => u.GameId == setUp.SuccessValue).OrderBy(u => u.Id).Select(u => new { u.Id, u.PlayerId }).FirstAsync();
        AssetBank? bank = await context.AssetBanks.FirstOrDefaultAsync(b => b.UnitInstanceId == unit.Id);

        if (bank is null)
        {
            bank = new AssetBank { PlayerId = unit.PlayerId, Kind = AssetBankKind.Unit, UnitInstanceId = unit.Id, NetworkKey = Guid.NewGuid() };
            context.AssetBanks.Add(bank);
            await context.SaveChangesAsync();
        }

        _assetBankId = bank.Id;
        _playerId = unit.PlayerId;
    }

    [Test, Description("A bank cannot hold two civilian rows of one nationality, because NULL rounds must collide in the unique index rather than be filtered out of it.")]
    public async Task ShouldRejectASecondRowForTheSameGroupAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        int civiliansId = await AssetIdAsync(context, _CIVILIANS_CODE);

        context.PopulationSegments.Add(BuildSegment(civiliansId, controlledSinceRound: null, healthyCount: 10, sickCount: 0));
        await context.SaveChangesAsync();

        context.PopulationSegments.Add(BuildSegment(civiliansId, controlledSinceRound: null, healthyCount: 5, sickCount: 0));

        Assert.That(async () => await context.SaveChangesAsync(), Throws.InstanceOf<DbUpdateException>());
    }

    [Test, Description("Two captures in different rounds stay two rows, because each group's time under control is what later decides when it converts.")]
    public async Task ShouldKeepTwoGroupsThatDifferOnlyByControlRoundAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        int slavesId = await AssetIdAsync(context, _SLAVES_CODE);

        context.PopulationSegments.AddRange(
            BuildSegment(slavesId, controlledSinceRound: 3, healthyCount: 100, sickCount: 0),
            BuildSegment(slavesId, controlledSinceRound: 6, healthyCount: 100, sickCount: 0));

        await context.SaveChangesAsync();

        Assert.That(await context.PopulationSegments.CountAsync(s => s.AssetBankId == _assetBankId), Is.EqualTo(2));
    }

    [Test, Description("A negative head count is rejected, because no reader can make sense of fewer than nobody.")]
    public async Task ShouldRejectANegativeCountAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        int civiliansId = await AssetIdAsync(context, _CIVILIANS_CODE);

        context.PopulationSegments.Add(BuildSegment(civiliansId, controlledSinceRound: null, healthyCount: 10, sickCount: -1));

        Assert.That(async () => await context.SaveChangesAsync(), Throws.InstanceOf<DbUpdateException>());
    }

    private static Task<int> AssetIdAsync(AscendantEmpireContext context, string code) =>
        context.Assets.Where(a => a.Code == code).Select(a => a.Id).SingleAsync();

    private PopulationSegment BuildSegment(int assetId, int? controlledSinceRound, int healthyCount, int sickCount) => new()
    {
        AssetBankId = _assetBankId,
        AssetId = assetId,
        NationalityPlayerId = _playerId,
        ControlledSinceRound = controlledSinceRound,
        HealthyCount = healthyCount,
        SickCount = sickCount
    };
}
