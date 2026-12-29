using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Settlements.Handlers;
using AscendantEmpire.BackendContracts.Settlements.GetSettlementPopulation;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.Domain.Enums.Structures;

using Microsoft.Extensions.Logging.Abstractions;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Settlements;

/// <summary>
/// Tests for <see cref="GetSettlementPopulationHandler"/>: who may read a Settlement's births and arrivals, and which Rounds are listed.
/// </summary>
/// <remarks>
/// In-memory: the handler is LINQ reads.
/// </remarks>
[TestFixture]
internal class GetSettlementPopulationHandlerTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 2;
    private const int _RIVAL_ID = 3;
    private const int _SETTLEMENT_ID = 1;
    private const int _OTHER_SETTLEMENT_ID = 2;

    [Test, Description("A rival's settlement reads as not found rather than refused, so the endpoint cannot reveal where a rival's settlements are.")]
    public async Task ShouldReportNotFoundWhenTheSettlementIsARivalsAsync()
    {
        await SeedSettlementAsync(_SETTLEMENT_ID, ownerPlayerId: _RIVAL_ID);

        Assert.That((await GetAsync()).StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
    }

    [Test, Description("A razed settlement no longer stands, so it has no population to read.")]
    public async Task ShouldReportNotFoundWhenTheSettlementIsRazedAsync()
    {
        await SeedSettlementAsync(_SETTLEMENT_ID, removedOnTurnId: 9);

        Assert.That((await GetAsync()).StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
    }

    [Test, Description("Only the latest rounds are listed, newest first, so the list stays short however long the game runs.")]
    public async Task ShouldListOnlyTheLatestRoundsNewestFirstAsync()
    {
        const int LAST_ROUND = GetSettlementPopulationHandler.MAX_ROUNDS + 3;

        await SeedSettlementAsync(_SETTLEMENT_ID);
        await RecordAsync([.. Enumerable.Range(1, LAST_ROUND).Select(round => Change(_SETTLEMENT_ID, round))]);

        SettlementPopulation population = (await GetAsync()).SuccessValue!;

        Assert.That(
            population.Rounds.Select(round => round.RoundNumber),
            Is.EqualTo(Enumerable.Range(4, GetSettlementPopulationHandler.MAX_ROUNDS).Reverse()));
    }

    [Test, Description("Births and arrivals are reported apart, and another settlement's are left out, so the player can see where these people came from.")]
    public async Task ShouldReportBirthsAndArrivalsApartForThisSettlementOnlyAsync()
    {
        await SeedSettlementAsync(_SETTLEMENT_ID);
        await SeedSettlementAsync(_OTHER_SETTLEMENT_ID);
        await RecordAsync(Change(_SETTLEMENT_ID, round: 4, births: 3, arrivals: 5), Change(_OTHER_SETTLEMENT_ID, round: 4, births: 1));

        SettlementPopulation population = (await GetAsync()).SuccessValue!;

        Assert.That(population.Rounds, Is.EqualTo(new[] { new SettlementPopulationRound { RoundNumber = 4, Births = 3, Arrivals = 5 } }));
    }

    private Task<ServiceResult<SettlementPopulation>> GetAsync()
    {
        var handler = new GetSettlementPopulationHandler(NullLogger<GetSettlementPopulationHandler>.Instance, DbFactory);

        return handler.Handle(new GetSettlementPopulationRequest(_GAME_ID, _PLAYER_ID, _SETTLEMENT_ID), CancellationToken.None);
    }

    private static SettlementPopulationChange Change(int settlementId, int round, int births = 0, int arrivals = 0)
    {
        return new SettlementPopulationChange { SettlementId = settlementId, RoundNumber = round, Births = births, Arrivals = arrivals };
    }

    private async Task RecordAsync(params SettlementPopulationChange[] changes)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.SettlementPopulationChanges.AddRange(changes);

        await context.SaveChangesAsync();
    }

    private async Task SeedSettlementAsync(int settlementId, int ownerPlayerId = _PLAYER_ID, int? removedOnTurnId = null)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.StructureInstances.Add(new StructureInstance
        {
            Id = settlementId,
            GameId = _GAME_ID,
            CampaignMapTileId = settlementId,
            StructureId = 1,
            SlotType = TileSlotType.Primary,
            OwnedByPlayerId = ownerPlayerId,
            CreatedOnTurnId = 1,
            CompletedOnTurnId = 1,
            RemovedOnTurnId = removedOnTurnId
        });

        context.Settlements.Add(new Settlement
        {
            Id = settlementId,
            GameId = _GAME_ID,
            StructureInstanceId = settlementId,
            FoundingPlayerId = ownerPlayerId,
            Tier = SettlementTier.Village,
            FoundedOnRoundNumber = 1,
            FoundedOnTurnId = 1
        });

        await context.SaveChangesAsync();
    }
}
