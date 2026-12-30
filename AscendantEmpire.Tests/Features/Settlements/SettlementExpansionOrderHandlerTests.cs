using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Settlements.Handlers;
using AscendantEmpire.BackendContracts.Settlements.GetSettlementExpansionOrder;
using AscendantEmpire.BackendContracts.Settlements.UpdateSettlementExpansionOrder;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.Domain.Enums.Structures;
using AscendantEmpire.FrontendContracts.Settlements.GetSettlementExpansionOrder;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

using ExpansionTileEntity = AscendantEmpire.Domain.Entities.Settlements.SettlementExpansionTile;

namespace AscendantEmpire.Tests.Features.Settlements;

/// <summary>
/// Tests for <see cref="GetSettlementExpansionOrderHandler"/> and <see cref="UpdateSettlementExpansionOrderHandler"/>: who may read and write a Settlement's expansion
/// order, and what is stored.
/// </summary>
/// <remarks>
/// In-memory: both handlers are LINQ reads and a delete-and-add saved once. The ordering rules have their own tests in <c>SettlementExpansionOrderTests</c>. The map is
/// 5 x 5, and the Player's finished village stands at (2, 2) owning the 3 x 3 block around it.
/// </remarks>
[TestFixture]
internal class SettlementExpansionOrderHandlerTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 2;
    private const int _RIVAL_ID = 3;
    private const int _SETTLEMENT_ID = 1;
    private const int _STRUCTURE_ID = 40;
    private const int _MAP_SIZE = 5;
    private const int _VILLAGE_X = 2;
    private const int _VILLAGE_Y = 2;

    private ISightDataReader _sightDataReader = null!;

    [SetUp]
    public void SetUpGeometry()
    {
        _sightDataReader = Substitute.For<ISightDataReader>();
        _sightDataReader
            .GetGeometryAsync(Arg.Any<AscendantEmpireContext>(), _GAME_ID, Arg.Any<CancellationToken>())
            .Returns(new CampaignMapGeometry(CampaignMapOffsetId: 1, Width: _MAP_SIZE, Height: _MAP_SIZE, WrapsHorizontally: false, WrapsVertically: false));
    }

    [Test, Description("A settlement completed before the order existed has no row, yet its own tile still reads as 1 and harvested.")]
    public async Task ShouldReturnTheSettlementTileAloneWhenNoOrderIsStoredAsync()
    {
        await SeedAsync();

        SettlementExpansionOrder order = (await GetAsync(_PLAYER_ID)).SuccessValue!;

        Assert.That(order.Tiles.Select(Describe), Is.EqualTo(new[] { "2,2 #1 Harvested" }));
    }

    [Test, Description("The stored order comes back by coordinate with each tile's status, which is what the Territory page draws its numbers from.")]
    public async Task ShouldReturnTheStoredOrderWithStatusesAsync()
    {
        await SeedAsync();
        await StoreAsync((_VILLAGE_X, _VILLAGE_Y, 1, SettlementExpansionStatus.Harvested), (3, 2, 2, SettlementExpansionStatus.Planned), (1, 1, 3, SettlementExpansionStatus.Harvested));

        SettlementExpansionOrder order = (await GetAsync(_PLAYER_ID)).SuccessValue!;

        Assert.That(order.Tiles.Select(Describe), Is.EqualTo(new[] { "2,2 #1 Harvested", "3,2 #2 Planned", "1,1 #3 Harvested" }));
    }

    [Test, Description("A rival's settlement reads as not found rather than refused, so the endpoint cannot reveal where a rival's settlements are.")]
    public async Task ShouldReportNotFoundWhenTheSettlementIsARivalsForTheReadAsync()
    {
        await SeedAsync(ownerPlayerId: _RIVAL_ID);

        Assert.That((await GetAsync(_PLAYER_ID)).StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
    }

    [Test, Description("An unfinished settlement owns no territory to order, so it is not found until it is complete.")]
    public async Task ShouldReportNotFoundWhenTheSettlementIsUnfinishedAsync()
    {
        await SeedAsync(complete: false);

        Assert.That((await GetAsync(_PLAYER_ID)).StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
    }

    [Test, Description("A captured settlement's order belongs to whoever holds it now: the capturer reads it and the founder no longer can.")]
    public async Task ShouldAnswerTheNewOwnerWhenTheSettlementWasCapturedAsync()
    {
        await SeedAsync(ownerPlayerId: _RIVAL_ID, founderPlayerId: _PLAYER_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That((await GetAsync(_RIVAL_ID)).HasSucceeded, Is.True);
            Assert.That((await GetAsync(_PLAYER_ID)).StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
        }
    }

    [Test, Description("A saved order is stored and handed back as the read would give it, so the page can take the response as the truth.")]
    public async Task ShouldStoreTheOrderAndReturnItAsync()
    {
        await SeedAsync();

        ServiceResult<SettlementExpansionOrder> result = await UpdateAsync(_PLAYER_ID, (3, 2), (1, 1));

        Assert.That(result.SuccessValue!.Tiles.Select(Describe), Is.EqualTo(new[] { "2,2 #1 Harvested", "3,2 #2 Planned", "1,1 #3 Planned" }));
        Assert.That((await GetAsync(_PLAYER_ID)).SuccessValue!.Tiles.Select(Describe), Is.EqualTo(result.SuccessValue.Tiles.Select(Describe)));
    }

    [Test, Description("Every kind of selection survives being stored: the save's answer and the next read agree on all of it, spare workers included.")]
    public async Task ShouldReadBackExactlyWhatASaveReturnedAsync()
    {
        await SeedAsync();
        await SetSpareWorkersAsync(12);
        await UpdateAsync(_PLAYER_ID, (3, 2), (1, 1));

        ExpansionTileCoord[] excluded = [new() { X = 3, Y = 3 }, new() { X = 1, Y = 2 }];
        SettlementExpansionOrder saved = (await CreateUpdateHandler().Handle(
            new UpdateSettlementExpansionOrderRequest(_GAME_ID, _PLAYER_ID, _SETTLEMENT_ID, [new ExpansionTileCoord { X = 1, Y = 1 }], excluded),
            CancellationToken.None)).SuccessValue!;

        SettlementExpansionOrder read = (await GetAsync(_PLAYER_ID)).SuccessValue!;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(saved.Tiles.Select(tile => tile.Selection).Distinct(), Is.EquivalentTo(Enum.GetValues<SettlementTileSelection>()), "The save must cover every selection.");
            Assert.That(read.Tiles, Is.EqualTo(saved.Tiles));
            Assert.That(new[] { saved.SpareWorkers, read.SpareWorkers }, Is.All.EqualTo(12));
        }
    }

    [Test, Description("A refused list writes nothing, so a bad request can never leave the order half-replaced.")]
    public async Task ShouldWriteNothingWhenATileIsRefusedAsync()
    {
        await SeedAsync();
        await UpdateAsync(_PLAYER_ID, (3, 2));

        ServiceResult<SettlementExpansionOrder> result = await UpdateAsync(_PLAYER_ID, (1, 1), (0, 0));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.EqualTo("Tile (0, 0) is not part of this settlement's territory."));
            Assert.That((await GetAsync(_PLAYER_ID)).SuccessValue!.Tiles.Select(Describe), Is.EqualTo(new[] { "2,2 #1 Harvested", "3,2 #2 Planned" }));
        }
    }

    [Test, Description("A coordinate off the map is refused by name rather than failing the request, because it is the client's mistake.")]
    public async Task ShouldRefuseACoordinateOffTheMapAsync()
    {
        await SeedAsync();

        ServiceResult<SettlementExpansionOrder> result = await UpdateAsync(_PLAYER_ID, (_MAP_SIZE, 0));

        Assert.That(result.Errors, Has.Some.EqualTo($"Tile ({_MAP_SIZE}, 0) is not on the map."));
    }

    [TestCase(true, false, Description = "A missing list of tiles is refused, because an absent body is a broken client, not a request to clear the order.")]
    [TestCase(false, true, Description = "A missing list of excluded tiles is refused, so an out-of-date client cannot silently clear every exclusion.")]
    public async Task ShouldRefuseAMissingListAsync(bool isTilesMissing, bool isExcludedMissing)
    {
        await SeedAsync();

        ServiceResult<SettlementExpansionOrder> result = await CreateUpdateHandler().Handle(
            new UpdateSettlementExpansionOrderRequest(_GAME_ID, _PLAYER_ID, _SETTLEMENT_ID, isTilesMissing ? null! : [], isExcludedMissing ? null! : []),
            CancellationToken.None);

        Assert.That(result.HasSucceeded, Is.False);
    }

    [Test, Description("A rival's settlement cannot be reordered, and is reported as not found for the same reason the read is.")]
    public async Task ShouldReportNotFoundWhenTheSettlementIsARivalsForTheUpdateAsync()
    {
        await SeedAsync(ownerPlayerId: _RIVAL_ID);

        Assert.That((await UpdateAsync(_PLAYER_ID, (3, 2))).StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
    }

    private GetSettlementExpansionOrderHandler CreateGetHandler()
    {
        return new GetSettlementExpansionOrderHandler(NullLogger<GetSettlementExpansionOrderHandler>.Instance, DbFactory, _sightDataReader);
    }

    private UpdateSettlementExpansionOrderHandler CreateUpdateHandler()
    {
        return new UpdateSettlementExpansionOrderHandler(NullLogger<UpdateSettlementExpansionOrderHandler>.Instance, DbFactory, _sightDataReader);
    }

    private Task<ServiceResult<SettlementExpansionOrder>> GetAsync(int playerId)
    {
        return CreateGetHandler().Handle(new GetSettlementExpansionOrderRequest(_GAME_ID, playerId, _SETTLEMENT_ID), CancellationToken.None);
    }

    private Task<ServiceResult<SettlementExpansionOrder>> UpdateAsync(int playerId, params (int X, int Y)[] tiles)
    {
        ExpansionTileCoord[] coords = [.. tiles.Select(tile => new ExpansionTileCoord { X = tile.X, Y = tile.Y })];

        return CreateUpdateHandler().Handle(new UpdateSettlementExpansionOrderRequest(_GAME_ID, playerId, _SETTLEMENT_ID, coords, []), CancellationToken.None);
    }

    private async Task SetSpareWorkersAsync(long spareWorkers)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        (await context.Settlements.SingleAsync()).SpareWorkers = spareWorkers;
        await context.SaveChangesAsync();
    }

    private static string Describe(ISettlementExpansionTile tile)
    {
        return $"{tile.X},{tile.Y} #{tile.Order} {tile.Status}";
    }

    private async Task StoreAsync(params (int X, int Y, int Order, SettlementExpansionStatus Status)[] rows)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.SettlementExpansionTiles.AddRange(rows.Select(row => new ExpansionTileEntity
        {
            SettlementId = _SETTLEMENT_ID,
            CampaignMapId = TileId(row.X, row.Y),
            ExpansionOrder = row.Order,
            Status = row.Status
        }));

        await context.SaveChangesAsync();
    }

    /// <summary>A 5 x 5 map with a village at (2, 2) owning the block around it.</summary>
    private async Task SeedAsync(int ownerPlayerId = _PLAYER_ID, int? founderPlayerId = null, bool complete = true)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        for (int y = 0; y < _MAP_SIZE; y++)
        {
            for (int x = 0; x < _MAP_SIZE; x++)
            {
                bool isOwned = Math.Abs(x - _VILLAGE_X) <= 1 && Math.Abs(y - _VILLAGE_Y) <= 1;

                context.CampaignMaps.Add(new CampaignMap
                {
                    CampaignMapId = TileId(x, y),
                    GameId = _GAME_ID,
                    XCoord = x,
                    YCoord = y,
                    BiomeTypeId = BiomeType.Grassland,
                    CampaignMapGeographyTypeId = CampaignMapGeographyType.Flat,
                    OwnedByPlayerId = isOwned ? ownerPlayerId : null,
                    OwnedBySettlementId = isOwned ? _SETTLEMENT_ID : null,
                    Biome = null!,
                    Geography = null!,
                    Game = null!,
                    FirstVisitor = null,
                    LastVisitor = null,
                    OwnedBy = null
                });
            }
        }

        context.StructureInstances.Add(new StructureInstance
        {
            Id = _STRUCTURE_ID,
            GameId = _GAME_ID,
            CampaignMapTileId = TileId(_VILLAGE_X, _VILLAGE_Y),
            StructureId = 30,
            SlotType = TileSlotType.Primary,
            Position = PositionOnTile.WholeTile,
            OwnedByPlayerId = ownerPlayerId,
            CreatedOnTurnId = 1,
            CompletedOnTurnId = complete ? 2 : null
        });

        context.Settlements.Add(new Settlement
        {
            Id = _SETTLEMENT_ID,
            GameId = _GAME_ID,
            StructureInstanceId = _STRUCTURE_ID,
            FoundingPlayerId = founderPlayerId ?? ownerPlayerId,
            Name = "Ravenhold",
            Tier = SettlementTier.Village,
            FoundedOnRoundNumber = 1,
            FoundedOnTurnId = 1
        });

        await context.SaveChangesAsync();
    }

    private static int TileId(int x, int y)
    {
        return 1 + (y * _MAP_SIZE) + x;
    }
}
