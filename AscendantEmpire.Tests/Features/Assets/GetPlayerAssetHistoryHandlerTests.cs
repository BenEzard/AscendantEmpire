using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Handlers;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.Assets.GetPlayerAssetHistory;
using AscendantEmpire.BackendContracts.Games.GetGameContext;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Turns;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.Domain.Enums.Structures;
using AscendantEmpire.Domain.Enums.Turns;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Assets;

/// <summary>
/// Tests for <see cref="GetPlayerAssetHistoryHandler"/>: how the per-Round records become one run of Rounds.
/// </summary>
/// <remarks>See <see cref="AssetBankTestBase"/> for the tier and the seeded fixture.</remarks>
[TestFixture]
internal class GetPlayerAssetHistoryHandlerTests : AssetBankTestBase
{
    private const int _CURRENT_ROUND = 7;
    private const int _SETTLEMENT_ID = 41;
    private const int _SECOND_SETTLEMENT_ID = 42;
    private const int _OTHER_GAME_ID = 2;
    private const int _DEFAULT_ROUND_COUNT = 20;

    private IMediator _mediator = null!;
    private GetPlayerAssetHistoryHandler _handler = null!;
    private int _oakLogId;

    [SetUp]
    public async Task CreateHandlerAndRoundAsync()
    {
        _mediator = Substitute.For<IMediator>();
        StubGameContext(playerIsInGame: true);

        _handler = new GetPlayerAssetHistoryHandler(
            NullLogger<GetPlayerAssetHistoryHandler>.Instance,
            _mediator,
            DbFactory,
            new CampaignTurnService(NullLogger<CampaignTurnService>.Instance, DbFactory));

        _oakLogId = await GetAssetIdAsync(_OAK_LOG_CODE);

        await SaveAsync(new TurnQueue { GameId = _GAME_ID, QueueType = TurnQueueType.Campaign, CurrentRoundNumber = _CURRENT_ROUND });
        await CreateLocatedSettlementAsync(_SETTLEMENT_ID);
        await CreateLocatedSettlementAsync(_SECOND_SETTLEMENT_ID, SettlementTier.Camp);
    }

    [Test, Description("Each Round adds up every Settlement's production and carries that Round's own usage and closing totals.")]
    public async Task ShouldLineUpTheRecordsOfEachRoundAsync()
    {
        await SaveAsync(
            Production(_CURRENT_ROUND - 1, _SETTLEMENT_ID, produced: 30, lost: 5),
            Production(_CURRENT_ROUND - 1, _SECOND_SETTLEMENT_ID, produced: 10),
            Usage(_CURRENT_ROUND - 1, used: 8),
            Total(_CURRENT_ROUND - 1, grandTotal: 120, withoutReserves: 100));

        PlayerAssetHistoryRound round = (await SendAsync()).Rounds.First();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(round.RoundNumber, Is.EqualTo(_CURRENT_ROUND - 1));
            Assert.That(round.RawProduced, Is.EqualTo(Raw(40)));
            Assert.That(round.RawLost, Is.EqualTo(Raw(5)));
            Assert.That(round.RawUsed, Is.EqualTo(Raw(8)));
            Assert.That(round.RawGrandTotal, Is.EqualTo(Raw(120)));
            Assert.That(round.RawTotalWithoutReserves, Is.EqualTo(Raw(100)));
        }
    }

    [Test, Description("The current Round has no stored total until it ends, so what is held now stands in for it, and what Forces carry is in neither figure.")]
    public async Task ShouldReportWhatIsHeldNowForTheCurrentRoundAsync()
    {
        await CreateBankAsync(_playerId, _SETTLEMENT_ID, new Dictionary<string, long> { [_OAK_LOG_CODE] = 10 });
        await CreateBankAsync(
            _playerId,
            _SECOND_SETTLEMENT_ID,
            new Dictionary<string, long> { [_OAK_LOG_CODE] = 5 },
            reserves: new Dictionary<string, long> { [_OAK_LOG_CODE] = 100 });
        await CreateUnitBankAsync(_playerId, unitInstanceId: 9, new Dictionary<string, long> { [_OAK_LOG_CODE] = 7 });

        PlayerAssetHistoryRound round = (await SendAsync()).Rounds.Last();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(round.RoundNumber, Is.EqualTo(_CURRENT_ROUND));
            Assert.That(round.RawGrandTotal, Is.EqualTo(Raw(115)));
            Assert.That(round.RawTotalWithoutReserves, Is.EqualTo(Raw(15)));
        }
    }

    [Test, Description("Once the Game is recording, a Round with no row for the Asset really was zero, so it is reported rather than skipped.")]
    public async Task ShouldReportARecordedRoundWithNoRowsAsZeroAsync()
    {
        await SaveAsync(Production(_CURRENT_ROUND - 2, _SETTLEMENT_ID, produced: 10));

        IReadOnlyCollection<PlayerAssetHistoryRound> rounds = (await SendAsync()).Rounds;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(rounds.Select(round => round.RoundNumber), Is.EqualTo(new[] { _CURRENT_ROUND - 2, _CURRENT_ROUND - 1, _CURRENT_ROUND }));
            Assert.That(rounds.ElementAt(1).RawProduced, Is.Zero);
            Assert.That(rounds.ElementAt(1).RawGrandTotal, Is.Zero);
        }
    }

    [Test, Description("Recording starts for the whole Game at once, so another Player's harvest shows this Player's earlier Rounds were recorded as zero.")]
    public async Task ShouldStartWhereAnyPlayerOfTheGameWasFirstRecordedAsync()
    {
        await SaveAsync(Production(_CURRENT_ROUND - 3, _SETTLEMENT_ID, produced: 10, playerId: _otherPlayerId));

        PlayerAssetHistoryRound first = (await SendAsync()).Rounds.First();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(first.RoundNumber, Is.EqualTo(_CURRENT_ROUND - 3));
            Assert.That(first.RawProduced, Is.Zero, "the other Player's harvest only marks the Round as recorded");
        }
    }

    [Test, Description("Another Game's records say nothing about when this one began recording, so unrecorded Rounds are still left out.")]
    public async Task ShouldIgnoreWhenAnotherGameWasFirstRecordedAsync()
    {
        await MoveToOtherGameAsync(_otherPlayerId);
        await SaveAsync(Production(_CURRENT_ROUND - 3, _SETTLEMENT_ID, produced: 10, playerId: _otherPlayerId));

        Assert.That((await SendAsync()).Rounds.Select(round => round.RoundNumber), Is.EqualTo(new[] { _CURRENT_ROUND }));
    }

    [TestCase(1, new[] { 7 }, Description = "One Round is the current one alone, since it counts towards the number asked for.")]
    [TestCase(3, new[] { 5, 6, 7 }, Description = "The most recent Rounds are kept and the older ones dropped.")]
    [TestCase(50, new[] { 4, 5, 6, 7 }, Description = "Asking for more than was recorded returns what there is rather than padding it.")]
    public async Task ShouldReportNoMoreRoundsThanAskedForAsync(int roundCount, int[] expectedRounds)
    {
        await SaveAsync(Production(4, _SETTLEMENT_ID, produced: 10));

        Assert.That((await SendAsync(roundCount)).Rounds.Select(round => round.RoundNumber), Is.EqualTo(expectedRounds));
    }

    [Test, Description("Settlements are ranked by this Round, and one that produced only last Round is kept so its fall shows.")]
    public async Task ShouldReportEachSettlementsProductionThisRoundAndLastAsync()
    {
        await SaveAsync(
            Production(_CURRENT_ROUND - 1, _SETTLEMENT_ID, produced: 50),
            Production(_CURRENT_ROUND, _SECOND_SETTLEMENT_ID, produced: 20, lost: 4));

        PlayerAssetHistorySettlement[] settlements = [.. (await SendAsync()).Settlements];

        Assert.That(settlements, Is.EqualTo(new[]
        {
            new PlayerAssetHistorySettlement
            {
                SettlementId = _SECOND_SETTLEMENT_ID,
                Name = null,
                Tier = SettlementTier.Camp,
                XCoord = _SECOND_SETTLEMENT_ID,
                YCoord = 1,
                RawProducedThisRound = Raw(20),
                RawLostThisRound = Raw(4),
                RawProducedLastRound = 0
            },
            new PlayerAssetHistorySettlement
            {
                SettlementId = _SETTLEMENT_ID,
                Name = $"Settlement {_SETTLEMENT_ID}",
                Tier = SettlementTier.Village,
                XCoord = _SETTLEMENT_ID,
                YCoord = 1,
                RawProducedThisRound = 0,
                RawLostThisRound = 0,
                RawProducedLastRound = Raw(50)
            }
        }));
    }

    [Test, Description("In the first recorded Round last Round is unknown rather than zero, or every Settlement would appear to have just started producing.")]
    public async Task ShouldReportNoLastRoundWhenItWasNotRecordedAsync()
    {
        await SaveAsync(Production(_CURRENT_ROUND, _SETTLEMENT_ID, produced: 20));

        Assert.That((await SendAsync()).Settlements.Single().RawProducedLastRound, Is.Null);
    }

    [Test, Description("The history is one Player's and one Asset's, so nothing of anybody else's or any other Asset's is counted.")]
    public async Task ShouldLeaveOutOtherPlayersAndOtherAssetsAsync()
    {
        int cedarLogId = await GetAssetIdAsync(_CEDAR_LOG_CODE);

        await SaveAsync(
            Production(_CURRENT_ROUND, _SETTLEMENT_ID, produced: 10, playerId: _otherPlayerId),
            Production(_CURRENT_ROUND, _SETTLEMENT_ID, produced: 10, assetId: cedarLogId));
        await CreateBankAsync(_otherPlayerId, _SETTLEMENT_ID, new Dictionary<string, long> { [_OAK_LOG_CODE] = 10 });
        await CreateBankAsync(_playerId, _SECOND_SETTLEMENT_ID, new Dictionary<string, long> { [_CEDAR_LOG_CODE] = 10 });

        PlayerAssetHistory history = await SendAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(history.Settlements, Is.Empty);
            Assert.That(history.Rounds.Single().RawProduced, Is.Zero);
            Assert.That(history.Rounds.Single().RawGrandTotal, Is.Zero);
        }
    }

    [Test, Description("A Player who is not in an in-progress Game is refused rather than answered from whatever records that Player id has.")]
    public async Task ShouldReturnNotFoundWhenThePlayerIsNotInTheGameAsync()
    {
        StubGameContext(playerIsInGame: false);

        Assert.That((await HandleAsync(_oakLogId, _DEFAULT_ROUND_COUNT)).StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
    }

    [Test, Description("An Asset that does not exist is not found, rather than reported as one the Player has never held.")]
    public async Task ShouldReturnNotFoundWhenThereIsNoSuchAssetAsync()
    {
        Assert.That((await HandleAsync(assetId: 999_999, _DEFAULT_ROUND_COUNT)).StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
    }

    [TestCase(0, false, Description = "No Rounds at all is a mistake in the request rather than an empty answer.")]
    [TestCase(-1, false, Description = "A negative number of Rounds is refused.")]
    [TestCase(1, true, Description = "The current Round alone is the least that can be asked for.")]
    public void ShouldValidateTheNumberOfRounds(int roundCount, bool expectedValid)
    {
        var validator = new GetPlayerAssetHistoryRequestValidator();

        Assert.That(validator.Validate(new GetPlayerAssetHistoryRequest(1, 1, 1, roundCount)).IsValid, Is.EqualTo(expectedValid));
    }

    private async Task<PlayerAssetHistory> SendAsync(int roundCount = _DEFAULT_ROUND_COUNT)
    {
        ServiceResult<PlayerAssetHistory> result = await HandleAsync(_oakLogId, roundCount);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        return result.SuccessValue!;
    }

    private Task<ServiceResult<PlayerAssetHistory>> HandleAsync(int assetId, int roundCount)
    {
        return _handler.Handle(new GetPlayerAssetHistoryRequest(_GAME_ID, _playerId, assetId, roundCount), CancellationToken.None);
    }

    private static long Raw(long whole)
    {
        return ScaledAmount.FromWhole(whole).RawValue;
    }

    private PlayerAssetProduction Production(int roundNumber, int settlementId, long produced, long lost = 0, int? playerId = null, int? assetId = null)
    {
        return new PlayerAssetProduction
        {
            PlayerId = playerId ?? _playerId,
            RoundNumber = roundNumber,
            AssetId = assetId ?? _oakLogId,
            SettlementId = settlementId,
            ProducedQuantity = Raw(produced),
            LostQuantity = Raw(lost)
        };
    }

    private PlayerAssetUsage Usage(int roundNumber, long used)
    {
        return new PlayerAssetUsage { PlayerId = _playerId, RoundNumber = roundNumber, AssetId = _oakLogId, UsedQuantity = Raw(used) };
    }

    private PlayerAssetRoundTotal Total(int roundNumber, long grandTotal, long withoutReserves)
    {
        return new PlayerAssetRoundTotal
        {
            PlayerId = _playerId,
            RoundNumber = roundNumber,
            AssetId = _oakLogId,
            GrandTotalQuantity = Raw(grandTotal),
            TotalWithoutReservesQuantity = Raw(withoutReserves)
        };
    }

    private async Task SaveAsync(params object[] entities)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.AddRange(entities);
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Creates a Settlement along with the Structure and tile it stands on, at (its id, 1).
    /// </summary>
    private async Task CreateLocatedSettlementAsync(int settlementId, SettlementTier tier = SettlementTier.Village)
    {
        await CreateSettlementAsync(settlementId, tier);

        await SaveAsync(
            new StructureInstance
            {
                Id = settlementId,
                GameId = _GAME_ID,
                CampaignMapTileId = settlementId,
                StructureId = 1,
                SlotType = TileSlotType.Primary,
                Position = PositionOnTile.WholeTile,
                OwnedByPlayerId = _playerId,
                CreatedOnTurnId = 1
            },
            new CampaignMap
            {
                CampaignMapId = settlementId,
                GameId = _GAME_ID,
                XCoord = settlementId,
                YCoord = 1,
                BiomeTypeId = BiomeType.Grassland,
                CampaignMapGeographyTypeId = CampaignMapGeographyType.Flat,
                Biome = null!,
                Geography = null!,
                Game = null!,
                FirstVisitor = null,
                LastVisitor = null,
                OwnedBy = null
            });
    }

    private async Task MoveToOtherGameAsync(int playerId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Player player = await context.Players.SingleAsync(row => row.Id == playerId);
        player.GameId = _OTHER_GAME_ID;

        await context.SaveChangesAsync();
    }

    private void StubGameContext(bool playerIsInGame)
    {
        GameContext[] contexts = playerIsInGame ? [new GameContext { GameId = _GAME_ID, GameName = "Test Game", Players = [] }] : [];

        _mediator
            .Send(Arg.Any<IRequest<ServiceResult<IReadOnlyCollection<GameContext>>>>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<IReadOnlyCollection<GameContext>>.Succeed(contexts));
    }
}
