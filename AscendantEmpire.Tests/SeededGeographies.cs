using AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;
using AscendantEmpire.BackendContracts.Geographies.AddCampaignMapGeography;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;

namespace AscendantEmpire.Tests;

/// <summary>
/// Geography rows as the real <c>GeographySeedData</c> writes them, for tests that upsert technologies whose requirements name one.
/// </summary>
internal static class SeededGeographies
{
    public static IEnumerable<CampaignGeography> BuildAll()
    {
        return GeographySeedData.Build().Select(ToEntity);
    }

    private static CampaignGeography ToEntity(AddOrUpdateCampaignMapGeographyDto seeded)
    {
        return new CampaignGeography
        {
            CampaignMapGeographyTypeId = seeded.CampaignMapGeographyType,
            Name = seeded.Name,
            RelativeElevation = seeded.RelativeElevation,
            MovementCost = seeded.MovementCost,
            IsWater = seeded.IsWater,
            IsTraversable = seeded.IsTraversable,
            MapEditorIcon = seeded.MapEditorIcon,
            IsPaintableOnCampaignMap = seeded.IsPaintableOnCampaignMap
        };
    }
}
