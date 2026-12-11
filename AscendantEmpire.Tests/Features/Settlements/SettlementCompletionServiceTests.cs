using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.Settlements.Services;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.Domain.Enums.Structures;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AscendantEmpire.Tests.Features.Settlements;

/// <summary>
/// Tests for <see cref="SettlementCompletionService"/>: what a Settlement is given when its Structure is finished, and what a construction site is not.
/// </summary>
/// <remarks>
/// In-memory, with the real provisioning, resolver and connectivity services, because the order they are saved and run in is what this service is for. The transaction it
/// needs is the caller's, and is covered by <c>SettleForceHandlerTests</c> on SQL Server.
/// </remarks>
[TestFixture]
internal class SettlementCompletionServiceTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 7;
    private const int _MAP_OFFSET_ID = 1_000;
    private const int _MAP_SIZE = 8;

    private const int _VILLAGE_ID = 10;
    private const int _CAMP_ID = 20;

    private SettlementCompletionService _service = null!;

    [SetUp]
    public async Task SetUpServiceAsync()
    {
        var connectivityService = new AssetNetworkConnectivityService(NullLogger<AssetNetworkConnectivityService>.Instance);

        _service = new SettlementCompletionService(
            new AssetBankProvisioningService(NullLogger<AssetBankProvisioningService>.Instance, connectivityService),
            new CampParentResolver(NullLogger<CampParentResolver>.Instance),
            connectivityService,
            NullLogger<SettlementCompletionService>.Instance);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.GameIndex.Add(new GameIndex
        {
            Id = _GAME_ID,
            CampaignMapIndexId = 1,
            GameName = "Settlement Opening Test",
            NumberOfPlayers = 2,
            CreationStatus = GameCreationStatus.SetupComplete,
            PlayStatus = GamePlayStatus.InProgress,
            CreatedAt = DateTimeOffset.UtcNow,
            GenerationSeed = 1,
            BattleMapSize = 50,
            CampaignMapOffsetId = _MAP_OFFSET_ID,
            MapWidth = _MAP_SIZE,
            MapHeight = _MAP_SIZE,
            HorizontalWrap = false,
            VerticalWrap = false
        });

        await context.SaveChangesAsync();
    }

    [TestCase(SettlementTier.Village, Description = "A finished village gets an empty, keyed bank, so anything it builds can have a cost.")]
    [TestCase(SettlementTier.Camp, Description = "A finished camp gets its own bank too, because the first settlement of a game is a camp and has to bank somewhere.")]
    public async Task ShouldGiveAFinishedSettlementItsBankAsync(SettlementTier tier)
    {
        await SeedSettlementAsync(_VILLAGE_ID, tier, x: 0);

        await SetUpAsync(_VILLAGE_ID);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        AssetBank bank = await context.AssetBanks.AsNoTracking().SingleAsync();
        Settlement settlement = await context.Settlements.AsNoTracking().SingleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(bank.PlayerId, Is.EqualTo(_PLAYER_ID));
            Assert.That(bank.SettlementId, Is.EqualTo(_VILLAGE_ID));
            Assert.That(bank.NetworkKey, Is.Not.EqualTo(Guid.Empty));
            Assert.That(await context.AssetBankBalances.AnyAsync(), Is.False, "Nothing seeds a starting quantity.");
            Assert.That(settlement.ParentSettlementId, Is.Null, "There is nothing else standing to feed.");
        }
    }

    [Test, Description("A camp finished beside a finished village is given it to feed and shares its network, which is what lets the per-Turn delivery run.")]
    public async Task ShouldAttachACampToAVillageAlreadyCompleteAsync()
    {
        await SeedSettlementAsync(_VILLAGE_ID, SettlementTier.Village, x: 0);
        await SetUpAsync(_VILLAGE_ID);
        await SeedSettlementAsync(_CAMP_ID, SettlementTier.Camp, x: 1);

        await SetUpAsync(_CAMP_ID);

        await AssertCampFeedsVillageAsync();
    }

    [Test, Description("A camp and a village finished in the same turn are joined, because both are saved before any parent is resolved.")]
    public async Task ShouldAttachACampToAVillageCompletedWithItAsync()
    {
        await SeedSettlementAsync(_VILLAGE_ID, SettlementTier.Village, x: 0);
        await SeedSettlementAsync(_CAMP_ID, SettlementTier.Camp, x: 1);

        await SetUpAsync(_CAMP_ID, _VILLAGE_ID);

        await AssertCampFeedsVillageAsync();
    }

    [Test, Description("A camp finished beside a village still being built feeds nobody, and the site gets no bank from its neighbour finishing.")]
    public async Task ShouldNotAttachACampToAVillageStillUnderConstructionAsync()
    {
        await SeedSettlementAsync(_VILLAGE_ID, SettlementTier.Village, x: 0, complete: false);
        await SeedSettlementAsync(_CAMP_ID, SettlementTier.Camp, x: 1);

        await SetUpAsync(_CAMP_ID);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Settlement camp = await context.Settlements.AsNoTracking().SingleAsync(settlement => settlement.Id == _CAMP_ID);
        int?[] bankedSettlementIds = await context.AssetBanks.AsNoTracking().Select(bank => bank.SettlementId).ToArrayAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(camp.ParentSettlementId, Is.Null);
            Assert.That(bankedSettlementIds, Is.EqualTo(new int?[] { _CAMP_ID }));
        }
    }

    [Test, Description("A site founded while banks were still created at founding keeps the one it has rather than failing the turn over a second.")]
    public async Task ShouldKeepABankTheSettlementAlreadyHasAsync()
    {
        await SeedSettlementAsync(_VILLAGE_ID, SettlementTier.Village, x: 0);

        await using (AscendantEmpireContext seed = await DbFactory.CreateDbContextAsync())
        {
            seed.AssetBanks.Add(new AssetBank { Id = 99, PlayerId = _PLAYER_ID, Kind = AssetBankKind.Settlement, SettlementId = _VILLAGE_ID, NetworkKey = Guid.NewGuid() });
            await seed.SaveChangesAsync();
        }

        await SetUpAsync(_VILLAGE_ID);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Assert.That((await context.AssetBanks.AsNoTracking().SingleAsync()).Id, Is.EqualTo(99));
    }

    [Test, Description("A finished structure that is nobody's settlement, a watch tower say, is given nothing.")]
    public async Task ShouldIgnoreAStructureThatIsNobodysSettlementAsync()
    {
        await SetUpAsync(555);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Assert.That(await context.AssetBanks.AnyAsync(), Is.False);
    }

    private async Task SetUpAsync(params int[] structureInstanceIds)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        ServiceResultBase result = await _service.SetUpCompletedSettlementsAsync(context, _GAME_ID, _PLAYER_ID, structureInstanceIds);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));
    }

    private async Task AssertCampFeedsVillageAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Settlement camp = await context.Settlements.AsNoTracking().SingleAsync(settlement => settlement.Id == _CAMP_ID);
        Guid[] networkKeys = await context.AssetBanks.AsNoTracking().Select(bank => bank.NetworkKey).ToArrayAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(camp.ParentSettlementId, Is.EqualTo(_VILLAGE_ID));
            Assert.That(networkKeys, Has.Length.EqualTo(2));
            Assert.That(networkKeys.Distinct().Count(), Is.EqualTo(1), "The camp shares the village's network.");
        }
    }

    /// <summary>A settlement and the structure it stands on, which shares its id.</summary>
    private async Task SeedSettlementAsync(int settlementId, SettlementTier tier, int x, bool complete = true)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.StructureInstances.Add(new StructureInstance
        {
            Id = settlementId,
            GameId = _GAME_ID,
            CampaignMapTileId = _MAP_OFFSET_ID + x,
            StructureId = 1,
            SlotType = TileSlotType.Primary,
            Position = PositionOnTile.WholeTile,
            OwnedByPlayerId = _PLAYER_ID,
            CreatedOnTurnId = 1,
            CompletedOnTurnId = complete ? 2 : null
        });

        context.Settlements.Add(new Settlement
        {
            Id = settlementId,
            GameId = _GAME_ID,
            StructureInstanceId = settlementId,
            FoundingPlayerId = _PLAYER_ID,
            Name = tier == SettlementTier.Camp ? null : $"Settlement {settlementId}",
            Tier = tier,
            Population = 0,
            FoundedOnRoundNumber = 1,
            FoundedOnTurnId = 1
        });

        await context.SaveChangesAsync();
    }
}
