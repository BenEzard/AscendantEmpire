using AscendantEmpire.BackendContracts.Settlements.UpsertBuildings;
using AscendantEmpire.Domain.Enums.Settlements;

namespace AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;

/// <summary>
/// The <c>settlement.Building</c> catalogue applied by the database seed.
/// </summary>
/// <remarks>
/// Each storage building grants what <c>SettlementStorageRules</c> grants its tier, because that figure is intended to move onto the building.
/// </remarks>
internal static class BuildingSeedData
{
    public const string STORAGE_PIT_CODE = "storage-pit";
    public const string VILLAGE_CENTRE_CODE = "village-centre";

    /// <summary>Stands in until each building has artwork of its own.</summary>
    private const string _PLACEHOLDER_IMAGE_PATH = "/resources/other/hut.svg";

    /// <summary>
    /// Builds the building catalogue rows to seed.
    /// </summary>
    public static IReadOnlyCollection<UpsertBuildingDto> Build()
    {
        return
        [
            StorageBuilding(
                code: STORAGE_PIT_CODE,
                displayName: "Storage Pit",
                description: "A pit dug to keep a camp's food and materials dry and out of reach of animals.",
                tier: SettlementTier.Camp,
                buildPointsRequired: 175_000,
                maxHitPoints: 100_000,
                storageCapacity: 2_000_000,
                footprint: 1),
            StorageBuilding(
                code: VILLAGE_CENTRE_CODE,
                displayName: "Village Centre",
                description: "The heart of the village, where its people gather and its goods are stored.",
                tier: SettlementTier.Village,
                buildPointsRequired: 1_400_000,
                maxHitPoints: 1_000_000,
                storageCapacity: 50_000_000,
                footprint: 1),
        ];
    }

    /// <summary>
    /// The building that gives a tier its general storage.
    /// </summary>
    /// <remarks>It has no footprint because every Settlement of the tier is given one on completion, so it must not use up space the player chooses how to fill.</remarks>
    /// <param name="buildPointsRequired">Raw Scale-1,000. One turn's work for 25 healthy humans at a camp, or 200 at a village.</param>
    /// <param name="maxHitPoints">Raw Scale-1,000. A placeholder, as nothing reads hit points yet.</param>
    /// <param name="storageCapacity">Raw Scale-1,000.</param>
    private static UpsertBuildingDto StorageBuilding(
        string code,
        string displayName,
        string description,
        SettlementTier tier,
        long buildPointsRequired,
        long maxHitPoints,
        long storageCapacity,
        int footprint)
    {
        return new UpsertBuildingDto
        {
            Code = code,
            DisplayName = displayName,
            Description = description,
            ImagePath = _PLACEHOLDER_IMAGE_PATH,
            MinSettlementTier = tier,
            MaxSettlementTier = tier,
            Footprint = footprint,
            BuildPointsRequired = buildPointsRequired,
            MaxHitPoints = maxHitPoints,
            StorageGrants = [new UpsertBuildingStorageGrantDto(StorageClassCode: null, Capacity: storageCapacity)]
        };
    }
}
