using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Battle.StartRound;
using AscendantEmpire.Domain.Entities.Battles;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Turns;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AscendantEmpire.Tests.Features.Turns.Services.TurnPipeline;

/// <summary>
/// Tests for <see cref="ReplenishBattleMovement"/>: which Forces get their battle movement back when a battle Round opens, and how often.
/// </summary>
/// <remarks>
/// In-memory: the process loads and saves through the change tracker, and reads the allowance as a scalar. That it works inside the Battle's own transaction is covered by
/// <c>BattleEngagementServicePersistenceTests</c>.
/// </remarks>
[TestFixture]
internal class ReplenishBattleMovementTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _ATTACKING_PLAYER_ID = 1;
    private const int _DEFENDING_PLAYER_ID = 2;
    private const int _BATTLE_ID = 10;
    private const int _TILE_ID = 112;
    private const int _OTHER_BATTLE_ID = 11;
    private const int _TEMPLATE_ID = 1;
    private const int _UNCOMPILED_TEMPLATE_ID = 2;
    private const long _BATTLEFIELD_MOVEMENT_POINTS = 6_500;

    private readonly ReplenishBattleMovement _process = new(NullLogger<ReplenishBattleMovement>.Instance);

    [SetUp]
    public async Task SetUpBattleAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.CompiledUnitTemplates.Add(new CompiledUnitTemplate
        {
            UnitTemplateId = _TEMPLATE_ID,
            DisplayName = "Cavalry",
            MapImagePath = "cavalry.png",
            BodyComponentId = 1,
            BattlefieldMovementPoints = _BATTLEFIELD_MOVEMENT_POINTS
        });

        context.Battles.Add(new Battle { Id = _BATTLE_ID, GameId = _GAME_ID, CampaignMapTileId = _TILE_ID, RowVersion = [] });

        await context.SaveChangesAsync();
    }

    /// <summary>Adds a Unit with a <see cref="BattleUnit"/> of the same id.</summary>
    private async Task AddForceAsync(
        int id,
        long battleMovementRemaining,
        int playerId = _ATTACKING_PLAYER_ID,
        int battleId = _BATTLE_ID,
        int unitTemplateId = _TEMPLATE_ID)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.UnitInstances.Add(TestUnits.WithCommand(new UnitInstance
        {
            Id = id,
            GameId = _GAME_ID,
            PlayerId = playerId,
            CampaignMapTileId = _TILE_ID,
            BattleId = battleId,
            UnitTemplateId = unitTemplateId,
            InitialStrength = 100,
            HealthyCount = 100
        }));

        context.BattleUnits.Add(new BattleUnit { Id = id, BattleId = battleId, UnitInstanceId = id, Size = 100, HealthyCount = 100, BattleMovementRemaining = battleMovementRemaining });

        await context.SaveChangesAsync();
    }

    private async Task SpendAsync(int id, long remaining)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        BattleUnit battleUnit = await context.BattleUnits.SingleAsync(unit => unit.Id == id);
        battleUnit.BattleMovementRemaining = remaining;

        await context.SaveChangesAsync();
    }

    private async Task<string> OpenRoundAsync(int roundNumber)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await _process.ProcessAsync(new TurnPipelineContextData(TurnPipelineType.StartBattleRound, _GAME_ID, roundNumber) { BattleId = _BATTLE_ID, SharedDbContext = context });
    }

    private async Task<long> MovementOfAsync(int id)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.BattleUnits.Where(unit => unit.Id == id).Select(unit => unit.BattleMovementRemaining).SingleAsync();
    }

    [Test, Description("Both sides' Forces are set to the plain allowance, because battle movement left over from the last Round does not carry the way campaign movement does.")]
    public async Task ShouldRestoreEverySidesForcesToTheAllowanceAsync()
    {
        await AddForceAsync(id: 1, battleMovementRemaining: 0);
        await AddForceAsync(id: 2, battleMovementRemaining: 500, playerId: _DEFENDING_PLAYER_ID);

        string error = await OpenRoundAsync(roundNumber: 2);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(error, Is.Empty);
            Assert.That(await MovementOfAsync(1), Is.EqualTo(_BATTLEFIELD_MOVEMENT_POINTS));
            Assert.That(await MovementOfAsync(2), Is.EqualTo(_BATTLEFIELD_MOVEMENT_POINTS));
        }
    }

    [Test, Description("A second run in the same Round does not hand back movement already spent in it, but the next Round does.")]
    public async Task ShouldRestoreOnlyOncePerRoundAsync()
    {
        await AddForceAsync(id: 1, battleMovementRemaining: 0);
        await OpenRoundAsync(roundNumber: 1);
        await SpendAsync(id: 1, remaining: 1_500);

        await OpenRoundAsync(roundNumber: 1);
        long afterSecondRun = await MovementOfAsync(1);

        await OpenRoundAsync(roundNumber: 2);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(afterSecondRun, Is.EqualTo(1_500));
            Assert.That(await MovementOfAsync(1), Is.EqualTo(_BATTLEFIELD_MOVEMENT_POINTS));
        }
    }

    [Test, Description("Every piece of a divided Unit moves for itself, so each gets the full allowance.")]
    public async Task ShouldReplenishEveryPieceOfADividedUnitAsync()
    {
        await AddForceAsync(id: 1, battleMovementRemaining: 0);

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.BattleUnits.Add(new BattleUnit { Id = 2, BattleId = _BATTLE_ID, UnitInstanceId = 1, BattleGroupNumber = 1, Size = 50, HealthyCount = 50 });
            await context.SaveChangesAsync();
        }

        await OpenRoundAsync(roundNumber: 1);

        Assert.That((await MovementOfAsync(1), await MovementOfAsync(2)), Is.EqualTo((_BATTLEFIELD_MOVEMENT_POINTS, _BATTLEFIELD_MOVEMENT_POINTS)));
    }

    [Test, Description("A Force in another Battle keeps to its own Battle's Rounds.")]
    public async Task ShouldLeaveForcesInAnotherBattleAloneAsync()
    {
        await AddForceAsync(id: 1, battleMovementRemaining: 500, battleId: _OTHER_BATTLE_ID);

        await OpenRoundAsync(roundNumber: 1);

        Assert.That(await MovementOfAsync(1), Is.EqualTo(500));
    }

    [Test, Description("A Force whose template has no compiled snapshot is skipped, so one orphan cannot stop the Battle from opening its Round.")]
    public async Task ShouldSkipAForceWithNoCompiledSnapshotAsync()
    {
        await AddForceAsync(id: 1, battleMovementRemaining: 500, unitTemplateId: _UNCOMPILED_TEMPLATE_ID);
        await AddForceAsync(id: 2, battleMovementRemaining: 0);

        string error = await OpenRoundAsync(roundNumber: 1);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(error, Is.Empty);
            Assert.That(await MovementOfAsync(1), Is.EqualTo(500));
            Assert.That(await MovementOfAsync(2), Is.EqualTo(_BATTLEFIELD_MOVEMENT_POINTS));
        }
    }
}
