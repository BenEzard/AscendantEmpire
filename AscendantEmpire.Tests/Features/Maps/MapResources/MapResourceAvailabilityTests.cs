using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Domain.Entities.Maps.MapResources;

namespace AscendantEmpire.Tests.Features.Maps.MapResources;

/// <summary>
/// Tests for how <see cref="MapResourceAvailability"/> treats obsolete Assets. Its locks are tested through the readers that use them.
/// </summary>
/// <remarks>On the in-memory tier, since it is LINQ reads only.</remarks>
[TestFixture]
internal class MapResourceAvailabilityTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 2;
    private const int _OTHER_PLAYER_ID = 3;
    private const int _TYPE_ID = 4;
    private const int _EMPTY_TYPE_ID = 5;

    private static readonly int[] _ASSET_IDS = [11, 12];

    [Test, Description("A type closes for a Player only once every Asset it can give is obsolete for them, wherever the type keeps its Assets.")]
    public async Task ShouldCloseATypeOnlyWhenEveryAssetIsObsoleteAsync([Values] AssetsHeldIn heldIn, [Values(0, 1, 2)] int obsoleteCount)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.MapResourceTypes.Add(BuildType(_TYPE_ID, heldIn));
        await ObsoleteAssetTestData.AddAsync(context, _GAME_ID, _PLAYER_ID, _ASSET_IDS.Take(obsoleteCount));

        MapResourceAvailability availability = await MapResourceAvailability.ReadAsync(context, _GAME_ID, _PLAYER_ID, CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(availability.UnavailableTypeIds.Contains(_TYPE_ID), Is.EqualTo(obsoleteCount == _ASSET_IDS.Length));
            Assert.That(availability.ObsoleteAssetIds, Is.EquivalentTo(_ASSET_IDS.Take(obsoleteCount)));
        }
    }

    [Test, Description("An Asset is obsolete from the Round its availability ends, for that Player only, and a type with no Assets is never obsolete.")]
    public async Task ShouldReadObsolescenceFromItsRoundForItsPlayerAsync([Values(-1, 0, 1)] int roundsFromNow, [Values(_PLAYER_ID, _OTHER_PLAYER_ID)] int readingPlayerId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.MapResourceTypes.AddRange(BuildType(_TYPE_ID, AssetsHeldIn.Yields), BuildType(_EMPTY_TYPE_ID, heldIn: null));
        await ObsoleteAssetTestData.AddAsync(context, _GAME_ID, _PLAYER_ID, _ASSET_IDS, ObsoleteAssetTestData.CURRENT_ROUND + roundsFromNow);

        MapResourceAvailability availability = await MapResourceAvailability.ReadAsync(context, _GAME_ID, readingPlayerId, CancellationToken.None);

        int[] expected = roundsFromNow <= 0 && readingPlayerId == _PLAYER_ID ? [_TYPE_ID] : [];
        Assert.That(availability.UnavailableTypeIds, Is.EquivalentTo(expected));
    }

    private static MapResourceType BuildType(int id, AssetsHeldIn? heldIn)
    {
        var type = new MapResourceType { Id = id, Code = $"TestType{id}", DisplayName = "Test Type", MapResourceCategoryId = 1 };

        for (int index = 0; index < _ASSET_IDS.Length; index++)
        {
            int assetId = _ASSET_IDS[index];

            switch (heldIn)
            {
                case AssetsHeldIn.Yields:
                    type.Yields.Add(new MapResourceTypeYield { AssetId = assetId, AmountPerUnit = 1_000 });
                    break;
                case AssetsHeldIn.Scenarios:
                    type.DistributionScenarios.Add(new MapResourceDistributionScenario
                    {
                        ScenarioNumber = index + 1,
                        Amounts = [new MapResourceDistributionScenarioAmount { AssetId = assetId, Amount = 1_000 }]
                    });
                    break;
                case AssetsHeldIn.Layers:
                    type.Layers.Add(new MapResourceTypeLayer { LayerNumber = index + 1, AssetId = assetId });
                    break;
            }
        }

        return type;
    }

    public enum AssetsHeldIn
    {
        Yields,
        Scenarios,
        Layers
    }
}
