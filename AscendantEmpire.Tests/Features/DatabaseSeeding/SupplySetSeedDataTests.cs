using AscendantEmpire.Application.Features.Assets.Handlers;
using AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;
using AscendantEmpire.BackendContracts.Assets;
using AscendantEmpire.BackendContracts.Assets.UpsertSupplySet;

namespace AscendantEmpire.Tests.Features.DatabaseSeeding;

/// <summary>
/// Tests that the authored supply-set seed data is internally coherent and resolves against the Asset seed.
/// </summary>
/// <remarks>
/// No database. Every set is enumerated in the seed data, membership included, so there is nothing here that needs committed Asset rows to know.
/// </remarks>
[TestFixture]
internal class SupplySetSeedDataTests
{
    private static readonly StringComparer _codeComparer = StringComparer.OrdinalIgnoreCase;

    [Test, Description("Every Asset code the sets name is one the Asset seed creates, so a renamed Asset cannot leave a member silently unresolvable.")]
    public void SeedData_NamesOnlyAssetCodesTheAssetSeedCreates()
    {
        HashSet<string> seededAssetCodes = new(AssetSeedCodes(), _codeComparer);

        string[] namedCodes = [.. SupplySetSeedData.BuildSets().SelectMany(set => set.Assets.Select(asset => asset.AssetCode))];

        string[] unknownCodes = [.. namedCodes.Where(code => !seededAssetCodes.Contains(code)).Distinct().Order()];

        Assert.That(unknownCodes, Is.Empty, $"Asset code(s) the Asset seed does not create: {string.Join(", ", unknownCodes)}");
    }

    [Test, Description("Every set holds at least one member and prices each above zero, which is what the upsert refuses a set for.")]
    public void Sets_SatisfyTheUpsertValidation()
    {
        using (Assert.EnterMultipleScope())
        {
            foreach (UpsertSupplySetDto set in SupplySetSeedData.BuildSets())
            {
                Assert.That(set.Assets, Is.Not.Empty, set.Code);
                Assert.That(set.Assets.Select(asset => asset.AmountPerUnit), Is.All.GreaterThan(0), set.Code);
            }
        }
    }

    [Test, Description("No set names the same Asset twice, which the unique index on a set's members would refuse.")]
    public void Sets_NameEachAssetAtMostOncePerSet()
    {
        using (Assert.EnterMultipleScope())
        {
            foreach (UpsertSupplySetDto set in SupplySetSeedData.BuildSets())
            {
                Assert.That(set.Assets.Select(asset => asset.AssetCode), Is.Unique, set.Code);
            }
        }
    }

    [Test, Description("No two sets share a code, since the seed matches on code and would otherwise write whichever it happened to keep.")]
    public void Sets_HaveUniqueCodes()
    {
        Assert.That(SupplySetSeedData.BuildSets().Select(set => set.Code), Is.Unique);
    }

    /// <summary>
    /// Every Asset code the Asset seed creates, derived the way the upsert derives them so a code is compared against what actually lands in the database.
    /// </summary>
    private static IEnumerable<string> AssetSeedCodes()
    {
        foreach (UpsertAssetMetaCategoryDto metaCategory in AssetSeedData.Build())
        {
            string metaCode = metaCategory.Code ?? UpsertAssetsHandler.ToProperCode(metaCategory.DisplayName);

            foreach (UpsertAssetCategoryDto category in metaCategory.Categories)
            {
                string categoryCode = category.Code ?? $"{metaCode}.{UpsertAssetsHandler.ToProperCode(category.DisplayName)}";

                foreach (UpsertAssetDto asset in category.Assets)
                {
                    yield return asset.Code ?? $"{categoryCode}.{UpsertAssetsHandler.ToProperCode(asset.DisplayName)}";
                }

                foreach (UpsertAssetGroupDto group in category.Groups)
                {
                    string groupCode = group.Code ?? $"{categoryCode}.{UpsertAssetsHandler.ToProperCode(group.DisplayName)}";

                    foreach (UpsertAssetDto asset in group.Assets)
                    {
                        yield return asset.Code ?? $"{groupCode}.{UpsertAssetsHandler.ToProperCode(asset.DisplayName)}";
                    }
                }
            }
        }
    }
}
