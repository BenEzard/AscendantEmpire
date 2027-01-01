using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.EndRound;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.Domain.Enums.Structures;
using AscendantEmpire.Domain.Enums.Turns;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AscendantEmpire.Tests.Features.Turns.Services.TurnPipeline;

/// <summary>
/// Tests for <see cref="HealTroops"/>: how many of a Force's injured recover at the end of the Round, and which Forces do not heal.
/// </summary>
[TestFixture]
internal class HealTroopsTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 3;
    private const int _OTHER_PLAYER_ID = 4;
    private const int _TILE_ID = 501;
    private const int _FORCE_ID = 1;
    private const int _ROUND_NUMBER = 6;

    private HealTroops _process = null!;

    [SetUp]
    public void SetUpProcess()
    {
        _process = new HealTroops(NullLogger<HealTroops>.Instance);
    }

    [TestCase(_PLAYER_ID, 25, Description = "Land the Player owns heals faster than the wild.")]
    [TestCase(null, 10, Description = "Unowned land heals slowly.")]
    [TestCase(_OTHER_PLAYER_ID, 0, Description = "Another Player's land heals nobody, not even the one that rounding up would give.")]
    public async Task ShouldHealByWhoOwnsTheTileAsync(int? tileOwnerPlayerId, int expectedHealed)
    {
        await AddTileAsync(tileOwnerPlayerId);
        await AddForceAsync(injuredCount: 1_000);

        await AssertHealedAsync(injuredBefore: 1_000, expectedHealed);
    }

    [TestCase(_PLAYER_ID, 9, null, 50, Description = "A Force in its own Settlement heals fastest.")]
    [TestCase(_PLAYER_ID, null, null, 25, Description = "An unfinished Settlement is no better than the owned tile it stands on.")]
    [TestCase(_PLAYER_ID, 9, 10, 25, Description = "A razed Settlement is no better than the owned tile it stood on.")]
    [TestCase(_OTHER_PLAYER_ID, 9, null, 0, Description = "Another Player's Settlement heals nobody.")]
    public async Task ShouldHealFastestInAnOwnStandingSettlementAsync(int holderPlayerId, int? completedOnTurnId, int? removedOnTurnId, int expectedHealed)
    {
        await AddTileAsync(holderPlayerId);
        await AddSettlementAsync(holderPlayerId, completedOnTurnId, removedOnTurnId);
        await AddForceAsync(injuredCount: 1_000);

        await AssertHealedAsync(injuredBefore: 1_000, expectedHealed);
    }

    [Test, Description("Healing rounds up, so a Force's last injured always recover in the end.")]
    public async Task ShouldHealAtLeastOneAsync()
    {
        await AddTileAsync(ownerPlayerId: null);
        await AddForceAsync(injuredCount: 1);

        await AssertHealedAsync(injuredBefore: 1, expectedHealed: 1);
    }

    [TestCase(_ROUND_NUMBER, 0, Description = "A Force that went short of food this Round does not heal.")]
    [TestCase(_ROUND_NUMBER - 1, 25, Description = "Having gone short in an earlier Round does not stop a Force healing once it is fed again.")]
    public async Task ShouldHealOnlyWhenFedThisRoundAsync(int starvedOnRound, int expectedHealed)
    {
        await AddTileAsync(_PLAYER_ID);
        await AddForceAsync(injuredCount: 1_000, starvedOnRound: starvedOnRound);

        await AssertHealedAsync(injuredBefore: 1_000, expectedHealed);
    }

    [Test, Description("A Force in a Battle does not heal, because its battle pieces' counts must keep adding up to its own.")]
    public async Task ShouldNotHealAForceInABattleAsync()
    {
        await AddTileAsync(_PLAYER_ID);
        await AddForceAsync(injuredCount: 1_000, battleId: 7);

        await AssertHealedAsync(injuredBefore: 1_000, expectedHealed: 0);
    }

    private async Task AssertHealedAsync(int injuredBefore, int expectedHealed)
    {
        string error = await _process.ProcessAsync(new TurnPipelineContextData(TurnPipelineType.EndCampaignRound, _GAME_ID, _ROUND_NUMBER) { SharedDbContext = OpenCallersContext() });

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        UnitInstance force = await context.UnitInstances.SingleAsync(unit => unit.Id == _FORCE_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(error, Is.Empty);
            Assert.That(force.HealthyCount, Is.EqualTo(100 + expectedHealed));
            Assert.That(force.InjuredCount, Is.EqualTo(injuredBefore - expectedHealed));
        }
    }

    private async Task AddTileAsync(int? ownerPlayerId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.CampaignMaps.Add(new CampaignMap
        {
            CampaignMapId = _TILE_ID,
            GameId = _GAME_ID,
            BiomeTypeId = BiomeType.Grassland,
            CampaignMapGeographyTypeId = CampaignMapGeographyType.Flat,
            OwnedByPlayerId = ownerPlayerId,
            Biome = null!,
            Geography = null!,
            Game = null!,
            FirstVisitor = null,
            LastVisitor = null,
            OwnedBy = null
        });

        await context.SaveChangesAsync();
    }

    private async Task AddSettlementAsync(int holderPlayerId, int? completedOnTurnId, int? removedOnTurnId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.StructureInstances.Add(new StructureInstance
        {
            Id = 100,
            GameId = _GAME_ID,
            CampaignMapTileId = _TILE_ID,
            StructureId = 1,
            SlotType = TileSlotType.Primary,
            OwnedByPlayerId = holderPlayerId,
            CreatedOnTurnId = 1,
            CompletedOnTurnId = completedOnTurnId,
            RemovedOnTurnId = removedOnTurnId
        });

        context.Settlements.Add(new Settlement
        {
            Id = 11,
            GameId = _GAME_ID,
            StructureInstanceId = 100,
            FoundingPlayerId = holderPlayerId,
            Tier = SettlementTier.Village,
            FoundedOnRoundNumber = 1,
            FoundedOnTurnId = 1
        });

        await context.SaveChangesAsync();
    }

    private async Task AddForceAsync(int injuredCount, int? starvedOnRound = null, int? battleId = null)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.UnitInstances.Add(TestUnits.WithCommand(new UnitInstance
        {
            Id = _FORCE_ID,
            GameId = _GAME_ID,
            PlayerId = _PLAYER_ID,
            CampaignMapTileId = _TILE_ID,
            UnitTemplateId = 1,
            InitialStrength = 100 + injuredCount,
            HealthyCount = 100,
            InjuredCount = injuredCount,
            StarvedOnRound = starvedOnRound,
            BattleId = battleId
        }));

        await context.SaveChangesAsync();
    }
}
