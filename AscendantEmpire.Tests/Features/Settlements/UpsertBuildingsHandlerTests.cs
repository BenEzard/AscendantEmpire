using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Settlements.Handlers;
using AscendantEmpire.BackendContracts.Settlements.UpsertBuildings;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Enums.Settlements;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AscendantEmpire.Tests.Features.Settlements;

/// <summary>
/// Tests what the building upsert writes and what it refuses.
/// </summary>
/// <remarks>
/// In-memory: the handler checks every rule itself. That the database repeats them is <see cref="BuildingConstraintTests"/>' concern.
/// </remarks>
[TestFixture]
internal class UpsertBuildingsHandlerTests : InMemoryTestBase
{
    private const string _ARMOURY_CODE = "Armoury";

    private static readonly UpsertBuildingDto _HALL = new()
    {
        Code = "hall",
        DisplayName = "Hall",
        ImagePath = "/hall.svg",
        MinSettlementTier = SettlementTier.Village,
        MaxSettlementTier = SettlementTier.Town,
        BuildPointsRequired = 1_000,
        MaxHitPoints = 2_000
    };

    private static readonly UpsertBuildingDto _GREAT_HALL = _HALL with { Code = "great-hall", DisplayName = "Great Hall", UpgradesFromCode = "hall" };

    [SetUp]
    public async Task SeedStorageClassAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.StorageClasses.Add(new StorageClass { Code = _ARMOURY_CODE, DisplayName = "Armoury" });
        await context.SaveChangesAsync();
    }

    [Test, Description("A new building is stored with every field it was given and its storage grants, general and for a class.")]
    public async Task ShouldCreateABuildingWithItsStorageGrantsAsync()
    {
        UpsertBuildingDto building = _HALL with
        {
            Description = "A hall.",
            Footprint = 3,
            CoExistInSettlement = null,
            CoExistInEmpire = 4,
            StorageGrants = [new UpsertBuildingStorageGrantDto(null, 10), new UpsertBuildingStorageGrantDto(_ARMOURY_CODE, 5)]
        };

        await UpsertSuccessfullyAsync(building);

        Building stored = (await ReadBuildingsAsync()).Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(stored.Code, Is.EqualTo("hall"));
            Assert.That(stored.DisplayName, Is.EqualTo("Hall"));
            Assert.That(stored.Description, Is.EqualTo("A hall."));
            Assert.That(stored.ImagePath, Is.EqualTo("/hall.svg"));
            Assert.That(stored.MinSettlementTier, Is.EqualTo(SettlementTier.Village));
            Assert.That(stored.MaxSettlementTier, Is.EqualTo(SettlementTier.Town));
            Assert.That(stored.UpgradesFromBuildingId, Is.Null);
            Assert.That(stored.Footprint, Is.EqualTo(3));
            Assert.That(stored.CoExistInSettlement, Is.Null);
            Assert.That(stored.CoExistInEmpire, Is.EqualTo(4));
            Assert.That(stored.BuildPointsRequired, Is.EqualTo(1_000));
            Assert.That(stored.MaxHitPoints, Is.EqualTo(2_000));
            Assert.That(
                stored.StorageGrants.Select(grant => (grant.StorageClass?.Code, grant.Capacity)),
                Is.EquivalentTo(new (string?, long)[] { (null, 10), (_ARMOURY_CODE, 5) }));
        }
    }

    [Test, Description("A code whose casing alone changed edits the stored row and keeps its stored casing, since a second row would be refused by the case-insensitive index.")]
    public async Task ShouldUpdateTheStoredRowWhenOnlyTheCasingOfTheCodeChangedAsync()
    {
        await UpsertSuccessfullyAsync(_HALL);
        await UpsertSuccessfullyAsync(_HALL with { Code = "HALL", DisplayName = "Renamed" });

        Building stored = (await ReadBuildingsAsync()).Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(stored.Code, Is.EqualTo("hall"));
            Assert.That(stored.DisplayName, Is.EqualTo("Renamed"));
        }
    }

    [Test, Description("Re-seeding leaves exactly the grants in the request, repricing one it keeps and removing one it no longer lists.")]
    public async Task ShouldReplaceStorageGrantsWithThoseInTheRequestAsync()
    {
        await UpsertSuccessfullyAsync(_HALL with
        {
            StorageGrants = [new UpsertBuildingStorageGrantDto(null, 10), new UpsertBuildingStorageGrantDto(_ARMOURY_CODE, 5)]
        });

        await UpsertSuccessfullyAsync(_HALL with { StorageGrants = [new UpsertBuildingStorageGrantDto(null, 20)] });

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        BuildingStorageGrant stored = await context.BuildingStorageGrants.SingleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(stored.StorageClassId, Is.Null);
            Assert.That(stored.Capacity, Is.EqualTo(20));
        }
    }

    [Test, Description("An upgrade may be listed before the building it upgrades from, so the order of the seed never matters.")]
    public async Task ShouldLinkAnUpgradeListedBeforeTheBuildingItUpgradesFromAsync()
    {
        await UpsertSuccessfullyAsync(_GREAT_HALL, _HALL);

        Assert.That(await ReadUpgradesFromCodeAsync("great-hall"), Is.EqualTo("hall"));
    }

    [Test, Description("An upgrade finds a building stored by an earlier request, matching its code without regard to case.")]
    public async Task ShouldLinkAnUpgradeToAStoredBuildingWhateverItsCasingAsync()
    {
        await UpsertSuccessfullyAsync(_HALL);
        await UpsertSuccessfullyAsync(_GREAT_HALL with { UpgradesFromCode = "HALL" });

        Assert.That(await ReadUpgradesFromCodeAsync("great-hall"), Is.EqualTo("hall"));
    }

    [Test, Description("Dropping the upgrade from the request clears the stored link, rather than leaving the old path in place.")]
    public async Task ShouldClearAnUpgradeTheRequestNoLongerNamesAsync()
    {
        await UpsertSuccessfullyAsync(_HALL, _GREAT_HALL);
        await UpsertSuccessfullyAsync(_GREAT_HALL with { UpgradesFromCode = null });

        Assert.That(await ReadUpgradesFromCodeAsync("great-hall"), Is.Null);
    }

    [Test, Description("A building cannot be an upgrade of itself, which would leave its line with no first step.")]
    public async Task ShouldRefuseABuildingThatUpgradesFromItselfAsync()
    {
        await AssertRefusedAsync("hall", _HALL with { UpgradesFromCode = "hall" });
    }

    [Test, Description("A loop closed by a stored building the request never names is still refused.")]
    public async Task ShouldRefuseALoopCompletedByAStoredBuildingAsync()
    {
        await UpsertSuccessfullyAsync(_HALL, _GREAT_HALL);

        ServiceResultBase result = await UpsertAsync(_HALL with { UpgradesFromCode = "great-hall" });

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.Contains("'hall' is part of an upgrade path that loops"));
            Assert.That(await ReadUpgradesFromCodeAsync("hall"), Is.Null);
        }
    }

    [Test, Description("An upgrade from a building that exists nowhere is refused by name.")]
    public async Task ShouldRefuseAnUnknownUpgradeCodeAsync()
    {
        await AssertRefusedAsync("missing-hall", _GREAT_HALL with { UpgradesFromCode = "missing-hall" });
    }

    [Test, Description("Storage for a class that does not exist is refused by name, rather than being stored as general storage.")]
    public async Task ShouldRefuseAnUnknownStorageClassCodeAsync()
    {
        await AssertRefusedAsync("Vault", _HALL with { StorageGrants = [new UpsertBuildingStorageGrantDto("Vault", 10)] });
    }

    [Test, Description("One building cannot grant the same storage twice, since which figure counted would be unclear.")]
    [TestCase(null, null, Description = "General storage twice.")]
    [TestCase("Armoury", "armoury", Description = "One class twice, differing only in case.")]
    public async Task ShouldRefuseOneClassGrantedTwiceAsync(string? firstClassCode, string? secondClassCode)
    {
        await AssertRefusedAsync("hall", _HALL with
        {
            StorageGrants = [new UpsertBuildingStorageGrantDto(firstClassCode, 10), new UpsertBuildingStorageGrantDto(secondClassCode, 20)]
        });
    }

    private static IEnumerable<TestCaseData> InvalidBuildings()
    {
        yield return InvalidBuilding("BlankCode", "Hall", _HALL with { Code = " " });
        yield return InvalidBuilding("BlankName", "hall", _HALL with { DisplayName = " " });
        yield return InvalidBuilding("BlankImagePath", "hall", _HALL with { ImagePath = " " });
        yield return InvalidBuilding("MaximumTierBelowMinimum", "hall", _HALL with { MaxSettlementTier = SettlementTier.Camp });
        yield return InvalidBuilding("UnknownMinimumTier", "hall", _HALL with { MinSettlementTier = (SettlementTier)99, MaxSettlementTier = null });
        yield return InvalidBuilding("UnknownMaximumTier", "hall", _HALL with { MaxSettlementTier = (SettlementTier)99 });
        yield return InvalidBuilding("CodeTooLong", "code", _HALL with { Code = new string('a', Building.CODE_MAX_LENGTH + 1) });
        yield return InvalidBuilding("NameTooLong", "hall", _HALL with { DisplayName = new string('a', Building.DISPLAY_NAME_MAX_LENGTH + 1) });
        yield return InvalidBuilding("DescriptionTooLong", "hall", _HALL with { Description = new string('a', Building.DESCRIPTION_MAX_LENGTH + 1) });
        yield return InvalidBuilding("ImagePathTooLong", "hall", _HALL with { ImagePath = new string('a', Building.IMAGE_PATH_MAX_LENGTH + 1) });
        yield return InvalidBuilding("NegativeFootprint", "hall", _HALL with { Footprint = -1 });
        yield return InvalidBuilding("NoneAllowedInSettlement", "hall", _HALL with { CoExistInSettlement = 0 });
        yield return InvalidBuilding("NoneAllowedInEmpire", "hall", _HALL with { CoExistInEmpire = 0 });
        yield return InvalidBuilding("NegativeBuildPoints", "hall", _HALL with { BuildPointsRequired = -1 });
        yield return InvalidBuilding("NoHitPoints", "hall", _HALL with { MaxHitPoints = 0 });
        yield return InvalidBuilding("GrantOfNothing", "hall", _HALL with { StorageGrants = [new UpsertBuildingStorageGrantDto(null, 0)] });
    }

    [Test, Description("A field outside its allowed range is refused, with the building named.")]
    [TestCaseSource(nameof(InvalidBuildings))]
    public async Task ShouldRefuseAnInvalidFieldAsync(string expectedInError, UpsertBuildingDto building)
    {
        await AssertRefusedAsync(expectedInError, building);
    }

    [Test, Description("Two codes differing only in case are refused by name, rather than passing validation and colliding on the unique index.")]
    public async Task ShouldRefuseCodesDifferingOnlyInCaseWithinOneRequestAsync()
    {
        await AssertRefusedAsync("hall", _HALL, _HALL with { Code = "HALL" });
    }

    [Test, Description("One bad building stops the whole request, so a failed seed never leaves half a catalogue.")]
    public async Task ShouldWriteNothingWhenOneBuildingOfSeveralIsInvalidAsync()
    {
        await AssertRefusedAsync("missing-hall", _HALL, _GREAT_HALL with { UpgradesFromCode = "missing-hall" });
    }

    private static TestCaseData InvalidBuilding(string name, string expectedInError, UpsertBuildingDto building)
    {
        return new TestCaseData(expectedInError, building).SetArgDisplayNames(name);
    }

    private async Task AssertRefusedAsync(string expectedInError, params UpsertBuildingDto[] buildings)
    {
        ServiceResultBase result = await UpsertAsync(buildings);
        List<Building> stored = await ReadBuildingsAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.Contains(expectedInError));
            Assert.That(stored, Is.Empty);
        }
    }

    private async Task UpsertSuccessfullyAsync(params UpsertBuildingDto[] buildings)
    {
        ServiceResultBase result = await UpsertAsync(buildings);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));
    }

    private async Task<ServiceResultBase> UpsertAsync(params UpsertBuildingDto[] buildings)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var handler = new UpsertBuildingsHandler(new NullLogger<UpsertBuildingsHandler>(), context);

        return await handler.Handle(new UpsertBuildingsRequest(buildings), CancellationToken.None);
    }

    private async Task<List<Building>> ReadBuildingsAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.Buildings
            .Include(building => building.UpgradesFrom)
            .Include(building => building.StorageGrants)
            .ThenInclude(grant => grant.StorageClass)
            .ToListAsync();
    }

    private async Task<string?> ReadUpgradesFromCodeAsync(string code)
    {
        List<Building> buildings = await ReadBuildingsAsync();

        return buildings.Single(building => building.Code == code).UpgradesFrom?.Code;
    }
}
