using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.Technologies;
using AscendantEmpire.Domain.Enums.UnitDesigns;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Tests;

/// <summary>
/// Stand-in rows for the catalogue entries the real <c>TechnologySeedData</c> grants, for tests that upsert it without seeding those catalogues.
/// </summary>
/// <remarks>
/// The upsert rejects a grant whose target code does not resolve, so the codes have to exist; nothing else about them matters to a technology test.
/// </remarks>
internal static class SeededGrantTargets
{
    private const string _STAND_IN_CODE = "GrantTargets";

    /// <summary>
    /// Adds and saves a bare row for each granted component and Asset code the context does not already hold.
    /// </summary>
    public static async Task AddAsync(AscendantEmpireContext context)
    {
        await AddUnitComponentsAsync(context);
        await AddAssetsAsync(context);
    }

    private static async Task AddUnitComponentsAsync(AscendantEmpireContext context)
    {
        string[] grantedCodes = GrantedCodes(TechnologyGrantTargetType.UnitComponent);

        HashSet<string> existingCodes = [.. await context.UnitComponents
            .Where(component => grantedCodes.Contains(component.Code))
            .Select(component => component.Code)
            .ToArrayAsync()];

        context.UnitComponents.AddRange(grantedCodes
            .Where(code => !existingCodes.Contains(code))
            .Select(code => new UnitComponent { Code = code, DisplayName = code, ComponentType = ComponentType.Weapon }));

        await context.SaveChangesAsync();
    }

    private static async Task AddAssetsAsync(AscendantEmpireContext context)
    {
        string[] grantedCodes = GrantedCodes(TechnologyGrantTargetType.Asset);

        string[] existingCodes = await context.Assets
            .Where(asset => grantedCodes.Contains(asset.Code))
            .Select(asset => asset.Code)
            .ToArrayAsync();

        string[] missingCodes = [.. grantedCodes.Except(existingCodes)];

        if (missingCodes.Length == 0)
        {
            return;
        }

        var metaCategory = new AssetMetaCategory { Code = _STAND_IN_CODE, DisplayName = _STAND_IN_CODE, SortOrder = 1, IconPath = "/icon.png" };
        var storageClass = new StorageClass { Code = _STAND_IN_CODE, DisplayName = _STAND_IN_CODE };
        var category = new AssetCategory
        {
            Code = _STAND_IN_CODE,
            DisplayName = _STAND_IN_CODE,
            CategoryType = AssetCategoryType.StandaloneAssets,
            SortOrder = 1,
            MetaCategory = metaCategory
        };

        context.Assets.AddRange(missingCodes.Select(code => new Asset
        {
            Code = code,
            DisplayName = code,
            IconPath = "/icon.png",
            IsGradedAsset = false,
            SortOrder = 1,
            MetaCategory = metaCategory,
            Category = category,
            StorageClassId = 0,
            StorageClass = storageClass
        }));

        await context.SaveChangesAsync();
    }

    private static string[] GrantedCodes(TechnologyGrantTargetType targetType)
    {
        return [.. TechnologySeedData.Build()
            .SelectMany(technology => technology.Grants)
            .Where(grant => grant.TargetType == targetType)
            .Select(grant => grant.TargetCode)
            .Distinct()];
    }
}
