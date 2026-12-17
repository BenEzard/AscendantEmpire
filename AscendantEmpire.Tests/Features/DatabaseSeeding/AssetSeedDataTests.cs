using AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;
using AscendantEmpire.Application.Features.Game.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.Assets;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Enums.Assets;

namespace AscendantEmpire.Tests.Features.DatabaseSeeding;

/// <summary>
/// Tests that the seeded asset catalogue is internally coherent and fits the columns and constraints the database will hold it in.
/// </summary>
/// <remarks>
/// <para>
/// No database — <see cref="AssetSeedData"/> is a static builder and every check here is over the payload it returns, before any handler sees it.
/// </para>
/// <para>
/// These pin what the upsert cannot: that no two rows collide on a code, that every code fits its column, and that each category populates the one of its two
/// child collections its <c>CategoryType</c> says it uses. A payload that fails any of them would be rejected by the handler or the database at seed time, with
/// a far less obvious message.
/// </para>
/// </remarks>
[TestFixture]
internal class AssetSeedDataTests
{
    private readonly IReadOnlyCollection<UpsertAssetMetaCategoryDto> _metaCategories = AssetSeedData.Build();

    [Test, Description("Every meta-category, category and group spells its code out, since everything beneath one derives its own code from that prefix.")]
    public void ShouldSpellOutCodesForEveryLevelAboveAAsset()
    {
        foreach (UpsertAssetMetaCategoryDto metaCategory in _metaCategories)
        {
            Assert.That(metaCategory.Code, Is.Not.Null.And.Not.Empty, $"Meta-category '{metaCategory.DisplayName}' has no code.");

            foreach (UpsertAssetCategoryDto category in metaCategory.Categories)
            {
                Assert.That(category.Code, Is.Not.Null.And.Not.Empty, $"Category '{category.DisplayName}' has no code.");

                foreach (UpsertAssetGroupDto group in category.Groups)
                {
                    Assert.That(group.Code, Is.Not.Null.And.Not.Empty, $"Group '{group.DisplayName}' has no code.");
                }
            }
        }
    }

    [Test, Description("The ammunition Assets spell their codes out and stay ungraded, since a weapon names one by code and has no quality model to pick a grade with.")]
    public void ShouldSeedAmmunitionUngradedWithExplicitCodes()
    {
        UpsertAssetDto[] ammunition = [.. AllCategories()
            .Where(category => category.Code == "Weapons.Ammunition")
            .SelectMany(category => category.Assets)];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(ammunition, Is.Not.Empty, "Nothing is seeded to fire.");
            Assert.That(ammunition.Select(asset => asset.Code), Has.All.Not.Null.And.All.StartsWith("Weapons.Ammunition."));
            Assert.That(ammunition.Select(asset => asset.IsGradedAsset), Has.All.False);
            Assert.That(ammunition.Select(asset => asset.Code), Does.Contain(AssetSeedData.SLING_SHOT));
        }
    }

    [Test, Description("No two rows at the same level share a code, because the upsert matches on code and would otherwise update whichever it happened to keep.")]
    public void ShouldGiveEveryRowAUniqueCodeWithinItsLevel()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(_metaCategories.Select(metaCategory => metaCategory.Code), Is.Unique, "Meta-category codes are not unique.");
            Assert.That(AllCategories().Select(category => category.Code), Is.Unique, "Category codes are not unique.");
            Assert.That(AllGroups().Select(group => group.Code), Is.Unique, "Group codes are not unique.");
            Assert.That(AllAssetCodes(), Is.Unique, "Asset codes are not unique.");
        }
    }

    [Test, Description("Every code fits the column it is stored in, so the seed fails here rather than on a truncation at insert time.")]
    public void ShouldKeepEveryCodeWithinItsColumnLength()
    {
        using (Assert.EnterMultipleScope())
        {
            foreach (UpsertAssetMetaCategoryDto metaCategory in _metaCategories)
            {
                Assert.That(metaCategory.Code!, Has.Length.LessThanOrEqualTo(AssetMetaCategory.MAX_CODE_LENGTH), $"Meta-category code '{metaCategory.Code}' is too long.");
            }

            foreach (UpsertAssetCategoryDto category in AllCategories())
            {
                Assert.That(category.Code!, Has.Length.LessThanOrEqualTo(AssetCategory.MAX_CODE_LENGTH), $"Category code '{category.Code}' is too long.");
            }

            foreach (UpsertAssetGroupDto group in AllGroups())
            {
                Assert.That(group.Code!, Has.Length.LessThanOrEqualTo(AssetGroup.MAX_CODE_LENGTH), $"Group code '{group.Code}' is too long.");
            }

            foreach (string code in AllAssetCodes())
            {
                Assert.That(code, Has.Length.LessThanOrEqualTo(Asset.MAX_CODE_LENGTH), $"Asset code '{code}' is too long.");
            }
        }
    }

    [Test, Description("Every display name and description fits its column, so no flavour text is silently truncated at insert time.")]
    public void ShouldKeepEveryNameAndDescriptionWithinItsColumnLength()
    {
        using (Assert.EnterMultipleScope())
        {
            foreach (UpsertAssetDto asset in AllAssets())
            {
                Assert.That(asset.DisplayName, Has.Length.LessThanOrEqualTo(Asset.MAX_DISPLAY_NAME_LENGTH), $"Asset name '{asset.DisplayName}' is too long.");

                if (asset.Description is not null)
                {
                    Assert.That(
                        asset.Description,
                        Has.Length.LessThanOrEqualTo(Asset.MAX_DESCRIPTION_LENGTH),
                        $"Description of '{asset.DisplayName}' is too long.");
                }
            }
        }
    }

    [Test, Description("A category fills exactly the one child collection its CategoryType uses, so no Asset is silently dropped by the upsert.")]
    public void ShouldPopulateOnlyTheChildCollectionTheCategoryTypeUses()
    {
        using (Assert.EnterMultipleScope())
        {
            foreach (UpsertAssetCategoryDto category in AllCategories())
            {
                if (category.CategoryType == AssetCategoryType.GroupedAssets)
                {
                    Assert.That(category.Groups, Is.Not.Empty, $"Grouped category '{category.DisplayName}' has no groups.");
                    Assert.That(category.Assets, Is.Empty, $"Grouped category '{category.DisplayName}' also lists assets directly, which the upsert ignores.");
                }
                else
                {
                    Assert.That(category.Assets, Is.Not.Empty, $"Standalone category '{category.DisplayName}' has no assets.");
                    Assert.That(category.Groups, Is.Empty, $"Standalone category '{category.DisplayName}' also lists groups, which the upsert ignores.");
                }
            }
        }
    }

    [Test, Description("A graded Asset is stocked once per grade under one display name, and each of those rows carries its own code.")]
    public void ShouldStockEachGradedAssetOncePerGrade()
    {
        IEnumerable<IGrouping<string, UpsertAssetDto>> gradedByName = AllAssets()
            .Where(asset => asset.IsGradedAsset)
            .GroupBy(asset => asset.DisplayName);

        using (Assert.EnterMultipleScope())
        {
            foreach (IGrouping<string, UpsertAssetDto> grades in gradedByName)
            {
                Assert.That(
                    grades.Select(asset => asset.AssetGrade),
                    Is.EquivalentTo(new[] { AssetGrade.Low, AssetGrade.Medium, AssetGrade.High }),
                    $"Graded asset '{grades.Key}' does not have exactly one row per grade.");

                foreach (UpsertAssetDto asset in grades)
                {
                    Assert.That(asset.Code, Is.Not.Null.And.Not.Empty, $"Graded asset '{grades.Key}' must spell its code out, since every grade shares the display name.");
                }
            }
        }
    }

    [Test, Description("An ungraded Asset carries no grade, so nothing shows a quality shield on something that has no qualities.")]
    public void ShouldLeaveUngradedAssetsWithoutAGrade()
    {
        UpsertAssetDto[] gradedButNotFlagged = [.. AllAssets().Where(r => r.IsGradedAsset == false && r.AssetGrade != AssetGrade.None)];

        Assert.That(gradedButNotFlagged.Select(r => r.DisplayName), Is.Empty, "Ungraded assets carrying a grade.");
    }

    [Test, Description("Every icon path is a root-relative public URL with forward slashes, since it is written to the database and used as an img src verbatim.")]
    public void ShouldPointEveryIconAtARootRelativePublicUrl()
    {
        IEnumerable<string> iconPaths = _metaCategories
            .Select(metaCategory => metaCategory.IconPath)
            .Concat(AllAssets().Select(asset => asset.IconPath))
            .OfType<string>()
            .Where(path => path.Length > 0);

        using (Assert.EnterMultipleScope())
        {
            foreach (string path in iconPaths)
            {
                Assert.That(path, Does.StartWith("/resources/"), $"Icon path '{path}' is not a root-relative public URL.");
                Assert.That(path, Does.Not.Contain("\\"), $"Icon path '{path}' uses backslashes.");
            }
        }
    }

    [Test, Description("Every starter asset code game setup demands resolves to a seeded Asset, so a rename in either file fails here rather than at game creation.")]
    public void ShouldSeedAAssetForEveryStarterCode()
    {
        string[] missingCodes = [.. GameSetupService.StarterAssetCodes.Except(AllAssetCodes(), StringComparer.OrdinalIgnoreCase)];

        Assert.That(missingCodes, Is.Empty, $"Starter asset codes with no seeded Asset: {string.Join(", ", missingCodes)}");
    }

    [Test, Description("Every starter meta-category code game setup demands resolves to a seeded AssetMetaCategory, on the same terms as the asset codes.")]
    public void ShouldSeedAMetaCategoryForEveryStarterCode()
    {
        IEnumerable<string> seededCodes = _metaCategories.Select(metaCategory => metaCategory.Code!);

        string[] missingCodes = [.. GameSetupService.StarterAssetMetaCategoryCodes.Except(seededCodes, StringComparer.OrdinalIgnoreCase)];

        Assert.That(missingCodes, Is.Empty, $"Starter meta-category codes with no seeded row: {string.Join(", ", missingCodes)}");
    }

    [Test, Description("A per-other-player category holds groups, since the projection copies its groups to every subject and a standalone one would give each of them a bare grid.")]
    public void ShouldGroupTheAssetsUnderEveryPerOtherPlayerCategory()
    {
        UpsertAssetCategoryDto[] templates = [.. AllCategories().Where(category => category.SubjectScope == AssetSubjectScope.PerOtherPlayer)];

        Assert.That(templates, Is.Not.Empty, "the population template is what the per-other-player projection exists for");

        using (Assert.EnterMultipleScope())
        {
            foreach (UpsertAssetCategoryDto template in templates)
            {
                Assert.That(template.CategoryType, Is.EqualTo(AssetCategoryType.GroupedAssets), $"{template.Code} is projected per player");
                Assert.That(template.Groups, Is.Not.Empty, $"{template.Code} would project an empty category onto every opponent");
            }
        }
    }

    [Test, Description("The two Experience assets are held per player, so nothing gives them a bank balance that would compete with the research pipeline's columns.")]
    public void ShouldHoldTheExperienceAssetsAtPlayerScope()
    {
        UpsertAssetCategoryDto experience = AllCategories().Single(category => category.Code == "Society.Experience");

        Assert.That(experience.Assets, Is.Not.Empty, "the experience category is what player-scoped storage exists for");

        using (Assert.EnterMultipleScope())
        {
            foreach (UpsertAssetDto asset in experience.Assets)
            {
                Assert.That(
                    asset.StorageScope,
                    Is.EqualTo(AssetStorageScope.Player),
                    $"'{asset.DisplayName}' is already held as PlayerResearchState / PlayerUnusedExperience columns");
            }
        }
    }

    [Test, Description("Civilians and the people a Player holds in subjugation are the statuses a population segment is stored under, so each must be banked or the readers look in the wrong store.")]
    public void ShouldBankEveryHeldPeopleStatus()
    {
        UpsertAssetDto[] heldAssets = [.. GroupAssets("Society.Population.MyPeople").Where(asset => asset.DisplayName == "Civilians"), .. GroupAssets("Society.ForeignPopulation.Subjugated")];

        Assert.That(heldAssets, Has.Length.EqualTo(4));

        using (Assert.EnterMultipleScope())
        {
            foreach (UpsertAssetDto asset in heldAssets)
            {
                Assert.That(asset.StorageScope, Is.EqualTo(AssetStorageScope.PopulationBank), $"'{asset.DisplayName}' is held in population segments");
            }
        }
    }

    [Test, Description("Our people held by another Player are that Player's subjugated segments seen by nationality, so banking them as well would count every captive twice.")]
    public void ShouldDeriveOurPeopleHeldByOthers()
    {
        UpsertAssetDto[] heldByOthers = [.. GroupAssets("Society.Population.MyPeople").Where(asset => asset.DisplayName != "Civilians")];

        Assert.That(heldByOthers, Has.Length.EqualTo(3));

        using (Assert.EnterMultipleScope())
        {
            foreach (UpsertAssetDto asset in heldByOthers)
            {
                Assert.That(asset.StorageScope, Is.EqualTo(AssetStorageScope.Derived), $"'{asset.DisplayName}' is read from other Players' banks by nationality");
            }
        }
    }

    [Test, Description("The services are counted off the force rosters, which stay their only source, so a soldier never has a second home in a population segment.")]
    public void ShouldDeriveEveryForcesFigure()
    {
        UpsertAssetDto[] forcesAssets = GroupAssets("Society.Population.Forces");

        Assert.That(forcesAssets, Is.Not.Empty);

        using (Assert.EnterMultipleScope())
        {
            foreach (UpsertAssetDto asset in forcesAssets)
            {
                Assert.That(asset.StorageScope, Is.EqualTo(AssetStorageScope.Derived), $"'{asset.DisplayName}' is derived from the rosters");
            }
        }
    }

    private UpsertAssetDto[] GroupAssets(string groupCode) =>
        [.. AllCategories().SelectMany(category => category.Groups).Where(group => group.Code == groupCode).SelectMany(group => group.Assets)];

    [Test, Description("Everything outside Society is held in a settlement bank, so a tangible asset cannot be seeded somewhere the drawdown service will not look.")]
    public void ShouldHoldEveryTangibleAssetInASettlementBank()
    {
        IEnumerable<UpsertAssetDto> tangibleAssets = _metaCategories
            .Where(metaCategory => metaCategory.Code != "Society")
            .SelectMany(metaCategory => metaCategory.Categories)
            .SelectMany(category => category.Groups.SelectMany(group => group.Assets).Concat(category.Assets));

        using (Assert.EnterMultipleScope())
        {
            foreach (UpsertAssetDto asset in tangibleAssets)
            {
                Assert.That(
                    asset.StorageScope,
                    Is.EqualTo(AssetStorageScope.SettlementBank),
                    $"'{asset.DisplayName}' is a tangible asset and belongs in a bank");
            }
        }
    }

    [Test, Description("Every seeded Asset names a storage class the storage-class seed builds, so a rename in either file fails here rather than at seed time.")]
    public void ShouldNameASeededStorageClassForEveryAsset()
    {
        string[] seededClassCodes = [.. StorageClassSeedData.Build().Select(storageClass => storageClass.Code)];

        string[] unknownClassCodes = [.. AllAssets()
            .Select(asset => asset.StorageClassCode)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Except(seededClassCodes, StringComparer.OrdinalIgnoreCase)];

        Assert.That(unknownClassCodes, Is.Empty, $"Storage class code(s) no class is seeded for: {string.Join(", ", unknownClassCodes)}");
    }

    [TestCase(StorageClassSeedData.PEOPLE, Description = "No population status is banked, so capacity never has to exempt the People class.")]
    [TestCase(StorageClassSeedData.INTANGIBLE, Description = "Experience points and the Force rows are kept nowhere, so capacity never has to exempt the Intangible class.")]
    public void ShouldSeedNoSettlementBankAssetInTheClass(string storageClassCode)
    {
        // These two classes exist because Asset.StorageClassId is required, not because anything stores them. Nothing reaches AssetBankBalance, which is what
        // lets per-settlement capacity ignore them instead of carrying a special case.
        string[] bankedAssets = [.. AllAssets()
            .Where(asset => string.Equals(asset.StorageClassCode, storageClassCode, StringComparison.OrdinalIgnoreCase))
            .Where(asset => asset.StorageScope == AssetStorageScope.SettlementBank)
            .Select(asset => asset.DisplayName)];

        Assert.That(bankedAssets, Is.Empty, $"'{storageClassCode}' asset(s) scoped to a settlement bank: {string.Join(", ", bankedAssets)}");
    }

    [Test, Description("Every Asset held in a settlement bank states a Carrying Weight, since a null one can never be carried and a new foodstuff without one would silently become dead weight.")]
    public void ShouldGiveEveryBankedAssetACarryingWeight()
    {
        string[] unpricedAssets = [.. AllAssets()
            .Where(asset => asset.StorageScope == AssetStorageScope.SettlementBank)
            .Where(asset => asset.CarryingWeight is null)
            .Select(asset => asset.DisplayName)];

        Assert.That(unpricedAssets, Is.Empty, $"Banked asset(s) with no Carrying Weight: {string.Join(", ", unpricedAssets)}");
    }

    [Test, Description("Every member of the human-food supply set weighs exactly one, which is what makes one quantity one individual's nutrition for one Turn and fixes the whole weight scale.")]
    public void ShouldWeighEveryHumanFoodMemberAtOne()
    {
        // Keyed on set membership rather than on the Foodstuffs meta-category: Poisons and Wild Herbs sit in that category and are not human food, so a
        // category-keyed check would pin rows the nutrition rule says nothing about.
        string[] humanFoodCodes = [.. SupplySetSeedData.BuildSets()
            .Where(set => set.Code == SupplySetSeedData.HUMAN_FOOD)
            .SelectMany(set => set.Assets.Select(member => member.AssetCode))];

        Dictionary<string, UpsertAssetDto> assetsByCode = AllAssetsWithCodes().ToDictionary(pair => pair.Code, pair => pair.Asset);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(humanFoodCodes, Is.Not.Empty, "The human-food set seeds no members, so this test would pass for the wrong reason.");

            foreach (string humanFoodCode in humanFoodCodes)
            {
                Assert.That(assetsByCode.ContainsKey(humanFoodCode), Is.True, $"'{humanFoodCode}' is in the human-food set but is not a seeded Asset");

                if (assetsByCode.TryGetValue(humanFoodCode, out UpsertAssetDto? asset))
                {
                    Assert.That(asset.CarryingWeight, Is.EqualTo(ScaledAmount.FromWhole(1).RawValue), $"'{asset.DisplayName}' is human food and must weigh one");
                }
            }
        }
    }

    [Test, Description("No Asset weighs more than twenty individuals could lift, which is the ceiling the calibration sets so nothing becomes uncarryable by any Force.")]
    public void ShouldKeepEveryCarryingWeightWithinTheCeiling()
    {
        long ceiling = ScaledAmount.FromWhole(60).RawValue;

        string[] overweightAssets = [.. AllAssets()
            .Where(asset => asset.CarryingWeight > ceiling)
            .Select(asset => $"{asset.DisplayName} ({asset.CarryingWeight})")];

        Assert.That(overweightAssets, Is.Empty, $"Asset(s) above the Carrying Weight ceiling of {ceiling}: {string.Join(", ", overweightAssets)}");
    }

    [Test, Description("The two Experience Assets and every population figure carry no Carrying Weight, so nothing can load points or people as cargo before RS-43 prices captives.")]
    public void ShouldLeaveNonBankedAssetsWithoutACarryingWeight()
    {
        string[] pricedAssets = [.. AllAssets()
            .Where(asset => asset.StorageScope != AssetStorageScope.SettlementBank)
            .Where(asset => asset.CarryingWeight is not null)
            .Select(asset => asset.DisplayName)];

        Assert.That(pricedAssets, Is.Empty, $"Asset(s) priced for carrying that no bank holds: {string.Join(", ", pricedAssets)}");
    }

    [Test, Description("Every grade of a graded Asset weighs the same, since a grade is a quality of the same thing rather than a different thing.")]
    public void ShouldWeighEveryGradeOfAGradedAssetAlike()
    {
        IEnumerable<IGrouping<string, UpsertAssetDto>> gradedByName = AllAssets()
            .Where(asset => asset.IsGradedAsset)
            .GroupBy(asset => asset.DisplayName);

        using (Assert.EnterMultipleScope())
        {
            foreach (IGrouping<string, UpsertAssetDto> grades in gradedByName)
            {
                Assert.That(
                    grades.Select(grade => grade.CarryingWeight).Distinct().Count(),
                    Is.EqualTo(1),
                    $"'{grades.Key}' prices its grades differently");
            }
        }
    }

    private IEnumerable<UpsertAssetCategoryDto> AllCategories()
    {
        return _metaCategories.SelectMany(metaCategory => metaCategory.Categories);
    }

    private IEnumerable<UpsertAssetGroupDto> AllGroups()
    {
        return AllCategories().SelectMany(category => category.Groups);
    }

    /// <summary>
    /// Every Asset in the catalogue, down both the grouped and the standalone path.
    /// </summary>
    private IEnumerable<UpsertAssetDto> AllAssets()
    {
        return AllGroups()
            .SelectMany(group => group.Assets)
            .Concat(AllCategories().SelectMany(category => category.Assets));
    }

    /// <summary>
    /// The code each Asset will be stored under, deriving the ones that leave it unset exactly as the upsert would.
    /// </summary>
    private IEnumerable<string> AllAssetCodes()
    {
        return AllAssetsWithCodes().Select(pair => pair.Code);
    }

    /// <summary>
    /// Every Asset paired with the code it will be stored under, for a check that has to resolve an Asset from a code another seed names.
    /// </summary>
    private IEnumerable<(string Code, UpsertAssetDto Asset)> AllAssetsWithCodes()
    {
        IEnumerable<(string, UpsertAssetDto)> grouped = AllGroups()
            .SelectMany(group => group.Assets.Select(asset => (asset.Code ?? $"{group.Code}.{ProperCode(asset.DisplayName)}", asset)));

        IEnumerable<(string, UpsertAssetDto)> standalone = AllCategories()
            .SelectMany(category => category.Assets.Select(asset => (asset.Code ?? $"{category.Code}.{ProperCode(asset.DisplayName)}", asset)));

        return grouped.Concat(standalone);
    }

    /// <summary>
    /// Mirrors the upsert's code derivation, so a derived code is length-checked and collision-checked as the one that will really be stored.
    /// </summary>
    private static string ProperCode(string name)
    {
        return string.Concat(
            System.Text.RegularExpressions.Regex.Split(name.Trim(), "[^a-zA-Z]+")
                .Where(word => word.Length > 0)
                .Select(word => char.ToUpperInvariant(word[0]) + word[1..].ToLowerInvariant()));
    }
}
