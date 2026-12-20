using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Settlements.Handlers;
using AscendantEmpire.BackendContracts.Settlements.GetSettlementBuildings;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.Domain.Enums.Structures;
using AscendantEmpire.FrontendContracts.Settlements.GetSettlementBuildings;

using Microsoft.Extensions.Logging.Abstractions;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Settlements;

/// <summary>
/// Tests for <see cref="GetSettlementBuildingsHandler"/>: who may read a Settlement's buildings, and how they are grouped and counted.
/// </summary>
/// <remarks>
/// In-memory: the handler is LINQ reads. The catalogue is a hall, a great hall that upgrades from it, and an unrelated hut with no limits.
/// </remarks>
[TestFixture]
internal class GetSettlementBuildingsHandlerTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 2;
    private const int _RIVAL_ID = 3;
    private const int _SETTLEMENT_ID = 1;
    private const int _OTHER_SETTLEMENT_ID = 2;
    private const int _HALL_ID = 10;
    private const int _GREAT_HALL_ID = 11;
    private const int _HUT_ID = 12;
    private const long _BUILD_POINTS_REQUIRED = 1_400_000;
    private const long _MAX_HIT_POINTS = 500_000;

    [Test, Description("A rival's settlement reads as not found rather than refused, so the endpoint cannot reveal where a rival's settlements are.")]
    public async Task ShouldReportNotFoundWhenTheSettlementIsARivalsAsync()
    {
        await SeedSettlementAsync(_SETTLEMENT_ID, ownerPlayerId: _RIVAL_ID);

        Assert.That((await GetAsync()).StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
    }

    [Test, Description("A razed settlement no longer stands, so it has no buildings to manage.")]
    public async Task ShouldReportNotFoundWhenTheSettlementIsRazedAsync()
    {
        await SeedSettlementAsync(_SETTLEMENT_ID, isRazed: true);

        Assert.That((await GetAsync()).StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
    }

    [Test, Description("A settlement completed before buildings existed has none, and still reports the capacity of its tier.")]
    public async Task ShouldReturnNoBuildingsWhenTheSettlementHasNoneAsync()
    {
        await SeedSettlementAsync(_SETTLEMENT_ID);

        SettlementBuildings buildings = (await GetAsync()).SuccessValue!;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(buildings.MaxFootprint, Is.EqualTo(20));
            Assert.That(buildings.CurrentFootprint, Is.Zero);
            Assert.That(buildings.Buildings, Is.Empty);
        }
    }

    [Test, Description("Each type is listed once with its own instances, and every instance adds its footprint to the settlement's.")]
    public async Task ShouldGroupInstancesUnderTheirTypeAndSumTheirFootprintAsync()
    {
        await SeedCatalogueAsync();
        await SeedSettlementAsync(_SETTLEMENT_ID);
        await BuildAsync(_SETTLEMENT_ID, _HUT_ID, _HALL_ID, _HUT_ID);

        SettlementBuildings buildings = (await GetAsync()).SuccessValue!;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(buildings.CurrentFootprint, Is.EqualTo(7), "Two huts of 2 and a hall of 3.");
            Assert.That(buildings.Buildings.Select(type => (type.Name, type.Instances.Count)), Is.EqualTo(new[] { ("Hall", 1), ("Hut", 2) }));
        }
    }

    [Test, Description("The settlement limit covers the whole upgrade line, so a building and its upgrade each report both while an unrelated building is left out.")]
    public async Task ShouldCountTheWholeUpgradeLineInTheSettlementAsync()
    {
        await SeedCatalogueAsync();
        await SeedSettlementAsync(_SETTLEMENT_ID);
        await BuildAsync(_SETTLEMENT_ID, _HALL_ID, _GREAT_HALL_ID, _HUT_ID);

        SettlementBuildings buildings = (await GetAsync()).SuccessValue!;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(TypeOf(buildings, _HALL_ID).NumberInSettlement, Is.EqualTo(2));
            Assert.That(TypeOf(buildings, _GREAT_HALL_ID).NumberInSettlement, Is.EqualTo(2));
            Assert.That(TypeOf(buildings, _HUT_ID).NumberInSettlement, Is.EqualTo(1));
        }
    }

    [TestCase(_PLAYER_ID, false, 3, Description = "The player's other settlement counts.")]
    [TestCase(_RIVAL_ID, false, 1, Description = "A rival's settlement does not.")]
    [TestCase(_PLAYER_ID, true, 1, Description = "A razed settlement does not.")]
    [Test, Description("The empire count covers the type alone across every settlement the player still holds.")]
    public async Task ShouldCountTheTypeAcrossThePlayersSettlementsAsync(int otherOwnerPlayerId, bool isOtherRazed, int expectedNumberInGame)
    {
        await SeedCatalogueAsync();
        await SeedSettlementAsync(_SETTLEMENT_ID);
        await SeedSettlementAsync(_OTHER_SETTLEMENT_ID, ownerPlayerId: otherOwnerPlayerId, isRazed: isOtherRazed);
        await BuildAsync(_SETTLEMENT_ID, _HALL_ID);
        await BuildAsync(_OTHER_SETTLEMENT_ID, _HALL_ID, _HALL_ID, _GREAT_HALL_ID);

        SettlementBuildings buildings = (await GetAsync()).SuccessValue!;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(TypeOf(buildings, _HALL_ID).NumberInGame, Is.EqualTo(expectedNumberInGame));
            Assert.That(TypeOf(buildings, _HALL_ID).NumberInSettlement, Is.EqualTo(1));
        }
    }

    [Test, Description("An upgrade is reported from the catalogue alone, so the last step of a line and a building outside any line report none.")]
    public async Task ShouldReportWhetherAnUpgradeExistsAsync()
    {
        await SeedCatalogueAsync();
        await SeedSettlementAsync(_SETTLEMENT_ID);
        await BuildAsync(_SETTLEMENT_ID, _HALL_ID, _GREAT_HALL_ID, _HUT_ID);

        SettlementBuildings buildings = (await GetAsync()).SuccessValue!;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(TypeOf(buildings, _HALL_ID).DoesAnUpgradeExist, Is.True);
            Assert.That(TypeOf(buildings, _GREAT_HALL_ID).DoesAnUpgradeExist, Is.False);
            Assert.That(TypeOf(buildings, _HUT_ID).DoesAnUpgradeExist, Is.False);
        }
    }

    [Test, Description("The limits come from the catalogue, with null kept as no limit rather than read as none allowed.")]
    public async Task ShouldReportTheCatalogueLimitsAsync()
    {
        await SeedCatalogueAsync();
        await SeedSettlementAsync(_SETTLEMENT_ID);
        await BuildAsync(_SETTLEMENT_ID, _HALL_ID, _HUT_ID);

        SettlementBuildings buildings = (await GetAsync()).SuccessValue!;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(TypeOf(buildings, _HALL_ID).MaxNumberInSettlement, Is.EqualTo(1));
            Assert.That(TypeOf(buildings, _HALL_ID).MaxNumberInGame, Is.EqualTo(4));
            Assert.That(TypeOf(buildings, _HUT_ID).MaxNumberInSettlement, Is.Null);
            Assert.That(TypeOf(buildings, _HUT_ID).MaxNumberInGame, Is.Null);
        }
    }

    [TestCase(_BUILD_POINTS_REQUIRED, _MAX_HIT_POINTS, true, true, Description = "Finished and undamaged.")]
    [TestCase(_BUILD_POINTS_REQUIRED, _MAX_HIT_POINTS - 1, true, false, Description = "Finished but damaged.")]
    [TestCase(_BUILD_POINTS_REQUIRED - 1, _MAX_HIT_POINTS, false, true, Description = "Unfinished by the smallest amount.")]
    [Test, Description("Build points and health are judged apart, on the raw figures, and reported on the display scale.")]
    public async Task ShouldReportEachInstancesProgressAndHealthAsync(long buildPoints, long hitPoints, bool expectedAtMaxBuildPoints, bool expectedAtMaxHealth)
    {
        await SeedCatalogueAsync();
        await SeedSettlementAsync(_SETTLEMENT_ID);
        await AddInstancesAsync(new SettlementBuilding { SettlementId = _SETTLEMENT_ID, BuildingId = _HUT_ID, BuildPointsProgress = buildPoints, HitPoints = hitPoints });

        ISettlementBuildingType hut = TypeOf((await GetAsync()).SuccessValue!, _HUT_ID);
        ISettlementBuildingInstance instance = hut.Instances.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(hut.MaxBuildPoints, Is.EqualTo(1_400m));
            Assert.That(hut.MaxHitPoints, Is.EqualTo(500m));
            Assert.That(instance.CurrentBuildPoints, Is.EqualTo(buildPoints / 1_000m));
            Assert.That(instance.CurrentHitPoints, Is.EqualTo(hitPoints / 1_000m));
            Assert.That(instance.IsAtMaxBuildPoints, Is.EqualTo(expectedAtMaxBuildPoints));
            Assert.That(instance.IsAtMaxHealth, Is.EqualTo(expectedAtMaxHealth));
        }
    }

    private static ISettlementBuildingType TypeOf(SettlementBuildings buildings, int buildingId)
    {
        return buildings.Buildings.Single(type => type.BuildingId == buildingId);
    }

    private Task<ServiceResult<SettlementBuildings>> GetAsync()
    {
        var handler = new GetSettlementBuildingsHandler(NullLogger<GetSettlementBuildingsHandler>.Instance, DbFactory);

        return handler.Handle(new GetSettlementBuildingsRequest(_GAME_ID, _PLAYER_ID, _SETTLEMENT_ID), CancellationToken.None);
    }

    private async Task SeedCatalogueAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.Buildings.AddRange(
            CreateBuilding(_HALL_ID, "Hall", footprint: 3, coExistInSettlement: 1, coExistInEmpire: 4),
            CreateBuilding(_GREAT_HALL_ID, "Great Hall", footprint: 5, coExistInSettlement: 1, coExistInEmpire: null, upgradesFromBuildingId: _HALL_ID),
            CreateBuilding(_HUT_ID, "Hut", footprint: 2, coExistInSettlement: null, coExistInEmpire: null));

        await context.SaveChangesAsync();
    }

    private static Building CreateBuilding(int id, string name, int footprint, int? coExistInSettlement, int? coExistInEmpire, int? upgradesFromBuildingId = null)
    {
        return new Building
        {
            Id = id,
            Code = name,
            DisplayName = name,
            ImagePath = "/resources/other/hut.svg",
            MinSettlementTier = SettlementTier.Camp,
            UpgradesFromBuildingId = upgradesFromBuildingId,
            Footprint = footprint,
            CoExistInSettlement = coExistInSettlement,
            CoExistInEmpire = coExistInEmpire,
            BuildPointsRequired = _BUILD_POINTS_REQUIRED,
            MaxHitPoints = _MAX_HIT_POINTS
        };
    }

    private async Task SeedSettlementAsync(int settlementId, int ownerPlayerId = _PLAYER_ID, bool isRazed = false)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.StructureInstances.Add(new StructureInstance
        {
            Id = settlementId,
            GameId = _GAME_ID,
            CampaignMapTileId = settlementId,
            StructureId = 30,
            SlotType = TileSlotType.Primary,
            Position = PositionOnTile.WholeTile,
            OwnedByPlayerId = ownerPlayerId,
            CreatedOnTurnId = 1,
            CompletedOnTurnId = 2,
            RemovedOnTurnId = isRazed ? 3 : null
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

    /// <summary>Puts one finished, undamaged building of each kind named in the Settlement.</summary>
    private Task BuildAsync(int settlementId, params int[] buildingIds)
    {
        return AddInstancesAsync([.. buildingIds.Select(buildingId => new SettlementBuilding
        {
            SettlementId = settlementId,
            BuildingId = buildingId,
            BuildPointsProgress = _BUILD_POINTS_REQUIRED,
            HitPoints = _MAX_HIT_POINTS
        })]);
    }

    private async Task AddInstancesAsync(params SettlementBuilding[] instances)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.SettlementBuildings.AddRange(instances);

        await context.SaveChangesAsync();
    }
}
