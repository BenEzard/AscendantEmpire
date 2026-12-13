using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.DatabaseSeeding.Handlers;
using AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;
using AscendantEmpire.Application.Features.Maps.Biomes.Services;
using AscendantEmpire.Application.Features.Maps.Depletion.Services;
using AscendantEmpire.Application.Features.Maps.MapResources.Handlers;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.Maps;

using NSubstitute;

namespace AscendantEmpire.Tests.Features.Assets;

/// <summary>
/// Pins the lookups that resolve an Asset code authored in C# against a row stored in another casing.
/// </summary>
/// <remarks>
/// The asset upsert never rewrites a stored code, so re-casing one in the source leaves the two spelled differently for good. Containerised because the in-memory
/// provider compares strings ordinally and would not return the row at all.
/// </remarks>
[TestFixture]
internal class AssetCodeLookupCollationTests : SqlServerTestBase
{
    [Test, Description("A material stored in another casing still resolves, since an omitted one is skipped and its harvest is silently never banked.")]
    public async Task ShouldResolveEveryMaterialWhenItsAssetIsStoredInAnotherCasingAsync()
    {
        await SeedRecasedAssetsAsync(MaterialResourceAssets.CodesByResource.Values);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        IReadOnlyDictionary<MaterialResource, int> idsByResource = await new MaterialAssetReader().GetAssetIdsAsync(context);

        Assert.That(idsByResource.Keys, Is.EquivalentTo(MaterialResourceAssets.CodesByResource.Keys));
    }

    [Test, Description("A foodstuff stored in another casing still resolves, since an omitted one is skipped and the land silently feeds nobody with it.")]
    public async Task ShouldResolveEveryFoodstuffWhenItsAssetIsStoredInAnotherCasingAsync()
    {
        await SeedRecasedAssetsAsync(SustenanceResourceAssets.CodesByResource.Values);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        IReadOnlyDictionary<SustenanceResource, int> idsByResource = await new SustenanceAssetReader().GetAssetIdsAsync(context);

        Assert.That(idsByResource.Keys, Is.EquivalentTo(SustenanceResourceAssets.CodesByResource.Keys));
    }

    [Test, Description("The map resource seed builds its catalogue from Assets stored in another casing, rather than passing its missing-Asset check and then throwing.")]
    public async Task ShouldSeedMapResourceTypesWhenTheirAssetsAreStoredInAnotherCasingAsync()
    {
        await SeedRecasedAssetsAsync(MapResourceTypeSeedData.AssetCodes);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        IMediator mediator = Substitute.For<IMediator>();
        mediator.Send(Arg.Any<PutMapResourceCatalogueRequest>(), Arg.Any<CancellationToken>()).Returns(ServiceResultBase.SuccessNoContent());

        ServiceResultBase result = await new SeedMapResourceTypesHandler(context, mediator).Handle(new SeedMapResourceTypesRequest(), CancellationToken.None);

        Assert.That(result.HasSucceeded, Is.True, string.Join("; ", result.Errors));
    }

    /// <summary>
    /// Writes one Asset per code, stored in upper case.
    /// </summary>
    private async Task SeedRecasedAssetsAsync(IEnumerable<string> codes)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var storageClass = new StorageClass { Code = "Probe", DisplayName = "Probe" };
        var metaCategory = new AssetMetaCategory { Code = "Probe", DisplayName = "Probe", SortOrder = 1, IconPath = "/icon.png" };

        var category = new AssetCategory
        {
            Code = "Probe.Category",
            DisplayName = "Probe Category",
            SortOrder = 1,
            CategoryType = AssetCategoryType.StandaloneAssets,
            MetaCategory = metaCategory
        };

        context.StorageClasses.Add(storageClass);
        context.AssetCategories.Add(category);
        await context.SaveChangesAsync();

        context.Assets.AddRange(codes.Select((code, index) => new Asset
        {
            Code = code.ToUpperInvariant(),
            DisplayName = code,
            IconPath = "/icon.png",
            IsGradedAsset = false,
            SortOrder = index + 1,
            AssetMetaCategoryId = metaCategory.Id,
            Category = category,
            StorageClassId = storageClass.Id
        }));

        await context.SaveChangesAsync();
    }
}
