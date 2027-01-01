using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Features.Settlements.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Maps.MapResources;
using AscendantEmpire.Domain.Enums;
using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Modifiers;
using AscendantEmpire.Tests.Features.Maps.MapResources;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AscendantEmpire.Tests.Features.Settlements;

/// <summary>
/// Tests for <see cref="SettlementPatchReader"/>: which MapResource patches on a Settlement's worked tiles its owner can harvest, and the habitat each grows by.
/// </summary>
/// <remarks>
/// <para>
/// On the in-memory tier: joins, a switch lookup and a grouping, with no transaction, raw SQL or database constraint in play.
/// </para>
/// <para>
/// No Game, Player or tile rows are written: the caller hands in each tile's terrain, and foreign keys are not enforced in memory. Every type has a Grassland habitat
/// with a ceiling of 1,000 and 10% growth unless a test says otherwise.
/// </para>
/// </remarks>
[TestFixture]
internal class SettlementPatchReaderTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _OTHER_GAME_ID = 9;
    private const int _PLAYER_ID = 2;
    private const int _TILE_ID = 112;
    private const int _OTHER_TILE_ID = 113;
    private const long _CEILING = 1_000_000;
    private const decimal _GROWTH = 0.10m;
    private const long _ONE_PER_UNIT = 1_000;

    private static readonly PatchTile _GRASSLAND_TILE = new(_TILE_ID, BiomeType.Grassland, CampaignMapGeographyType.Flat);

    private SettlementPatchReader _reader = null!;
    private int _berriesAssetId;
    private int _hidesAssetId;

    [SetUp]
    public async Task SeedCatalogueAsync()
    {
        _reader = new SettlementPatchReader(new MapResourceRegenerationReader(), new PlayerPatchYieldBonusReader(), NullLogger<SettlementPatchReader>.Instance);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        _berriesAssetId = await AddAssetAsync(context, "Foodstuffs.PlantFoods.Berries");
        _hidesAssetId = await AddAssetAsync(context, "RawMaterials.RawMaterials.Hides");
    }

    [Test, Description("The ordinary case: a discovered renewable patch comes back with its quantity, its yield and the growth of the habitat covering its tile.")]
    public async Task ShouldReturnADiscoveredRenewablePatchWithItsHabitatAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int typeId = await AddTypeAsync(context, "berries", [(_berriesAssetId, _ONE_PER_UNIT, true)]);
        int instanceId = await AddDiscoveredInstanceAsync(context, typeId, quantityWhole: 600);

        SettlementPatch patch = (await ReadTileAsync(context)).Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(patch.MapResourceInstanceId, Is.EqualTo(instanceId));
            Assert.That(patch.ExtractionMethod, Is.EqualTo(ExtractionMethod.Gather));
            Assert.That(patch.IsDistribution, Is.False);
            Assert.That(patch.QuantityRaw, Is.EqualTo(600_000));
            Assert.That(patch.FirstWorkedQuantityRaw, Is.EqualTo(600_000), "Nobody has worked it yet, so it is what it holds now.");
            Assert.That(patch.GrowthPercentage, Is.EqualTo(_GROWTH));
            Assert.That(patch.Yields, Is.EqualTo(new[] { new SettlementPatchYield(_berriesAssetId, _ONE_PER_UNIT) }).AsCollection);
        }
    }

    [Test, Description("A patch carries its owner's yield bonuses summed; a modifier to another figure of the type, or belonging to another Player or Game, is not a yield bonus.")]
    public async Task ShouldCarryOnlyTheOwnersYieldBonusesAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int typeId = await AddTypeAsync(context, "berries", [(_berriesAssetId, _ONE_PER_UNIT, true)]);
        await AddDiscoveredInstanceAsync(context, typeId, quantityWhole: 600);

        context.PlayerMapResourceModifiers.AddRange(
            BuildModifier(sourceId: 1, flatValue: 100),
            BuildModifier(sourceId: 2, flatValue: 50),
            BuildModifier(sourceId: 3, flatValue: 7, target: MapResourceModifierTarget.GrowthPercentage),
            BuildModifier(sourceId: 4, flatValue: 7, playerId: _PLAYER_ID + 1),
            BuildModifier(sourceId: 5, flatValue: 7, playerId: _PLAYER_ID + 1, gameId: _OTHER_GAME_ID));
        await context.SaveChangesAsync();

        Assert.That((await ReadTileAsync(context)).Single().MaximumYieldBonus.RawValue, Is.EqualTo(150));

        PlayerMapResourceModifier BuildModifier(
            int sourceId,
            long flatValue,
            MapResourceModifierTarget target = MapResourceModifierTarget.MaximumYieldBonus,
            int playerId = _PLAYER_ID,
            int gameId = _GAME_ID)
        {
            return new PlayerMapResourceModifier
            {
                GameId = gameId,
                PlayerId = playerId,
                SourceType = ModifierSourceType.Technology,
                SourceId = sourceId,
                MapResourceTypeId = typeId,
                Target = target,
                FlatValue = flatValue
            };
        }
    }

    [Test, Description("A patch the owner has not discovered is not harvested, the same gate Take Resources applies, since a Player cannot work what they do not know is there.")]
    public async Task ShouldSkipAnUndiscoveredPatchAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int typeId = await AddTypeAsync(context, "berries", [(_berriesAssetId, _ONE_PER_UNIT, true)]);
        await AddInstanceAsync(context, typeId, quantityWhole: 600);

        Assert.That(await ReadTileAsync(context), Is.Empty);
    }

    [Test, Description("A research-gated type is not harvested until the owner has researched it, so a fishing village cannot strip a fishery before the Player can order a Force to.")]
    public async Task ShouldSkipAResearchGatedTypeThatIsNotResearchedAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int typeId = await AddTypeAsync(context, "fish", [(_berriesAssetId, _ONE_PER_UNIT, true)], method: ExtractionMethod.Fish, requiresResearchToExtract: true);
        await AddDiscoveredInstanceAsync(context, typeId, quantityWhole: 600);
        await AddTypeKnowledgeAsync(context, typeId, researchedOnRound: null);

        Assert.That(await ReadTileAsync(context), Is.Empty);
    }

    [Test, Description("Once the owner has researched a gated type its patches are harvested, so the gate opens rather than withholding the type forever.")]
    public async Task ShouldReturnAResearchGatedTypeOnceResearchedAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int typeId = await AddTypeAsync(context, "fish", [(_berriesAssetId, _ONE_PER_UNIT, true)], method: ExtractionMethod.Fish, requiresResearchToExtract: true);
        await AddDiscoveredInstanceAsync(context, typeId, quantityWhole: 600);
        await AddTypeKnowledgeAsync(context, typeId, researchedOnRound: 3);

        Assert.That(await ReadTileAsync(context), Has.Exactly(1).Items);
    }

    [Test, Description("A Distribution such as Timber is read with its amounts and their total, and no yields, since all its Assets are always given.")]
    public async Task ShouldReturnADistributionWithItsAmountsAndTotalAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int typeId = await AddTypeAsync(context, "timber", [], method: ExtractionMethod.Fell, isDistribution: true);
        int instanceId = await AddDiscoveredInstanceAsync(context, typeId, quantityWhole: null);
        await AddAmountAsync(context, instanceId, _berriesAssetId, 200_000);
        await AddAmountAsync(context, instanceId, _hidesAssetId, 50_000);

        SettlementPatch patch = (await ReadTileAsync(context)).Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(patch.IsDistribution, Is.True);
            Assert.That(patch.QuantityRaw, Is.EqualTo(250_000));
            Assert.That(patch.Amounts.ToDictionary(amount => amount.AssetId, amount => amount.Amount), Is.EquivalentTo(new Dictionary<int, long> { [_berriesAssetId] = 200_000, [_hidesAssetId] = 50_000 }));
            Assert.That(patch.Yields, Is.Empty);
        }
    }

    [Test, Description("An exhausted patch is not harvested: it is dormant, and regeneration alone decides whether it comes back.")]
    public async Task ShouldSkipAnExhaustedPatchAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int typeId = await AddTypeAsync(context, "berries", [(_berriesAssetId, _ONE_PER_UNIT, true)]);
        await AddDiscoveredInstanceAsync(context, typeId, quantityWhole: 0);

        Assert.That(await ReadTileAsync(context), Is.Empty);
    }

    [Test, Description("A Distribution whose every Asset is gone is not harvested, the Distribution's form of an exhausted patch.")]
    public async Task ShouldSkipAnExhaustedDistributionAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int typeId = await AddTypeAsync(context, "timber", [], method: ExtractionMethod.Fell, isDistribution: true);
        int instanceId = await AddDiscoveredInstanceAsync(context, typeId, quantityWhole: null);
        await AddAmountAsync(context, instanceId, _berriesAssetId, 0);

        Assert.That(await ReadTileAsync(context), Is.Empty);
    }

    [Test, Description("A yield the owner has switched off is dropped, so it is not banked, while the patch is still harvested for the yields left on.")]
    public async Task ShouldDropASwitchedOffYieldAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int typeId = await AddTypeAsync(context, "deer", [(_berriesAssetId, _ONE_PER_UNIT, true), (_hidesAssetId, 500, false)], method: ExtractionMethod.Hunt);
        await AddDiscoveredInstanceAsync(context, typeId, quantityWhole: 100);

        SettlementPatch patch = (await ReadTileAsync(context)).Single();

        Assert.That(patch.Yields.Select(yield => yield.AssetId), Is.EqualTo(new[] { _berriesAssetId }).AsCollection);
    }

    [Test, Description("A patch with every yield switched off is not harvested, since stripping it would hand the Settlement nothing.")]
    public async Task ShouldSkipAPatchWhoseEveryYieldIsOffAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int typeId = await AddTypeAsync(context, "berries", [(_berriesAssetId, _ONE_PER_UNIT, true)]);
        await AddDiscoveredInstanceAsync(context, typeId, quantityWhole: 600);
        await AddYieldSwitchAsync(context, typeId, _berriesAssetId, isEnabled: false);

        Assert.That(await ReadTileAsync(context), Is.Empty);
    }

    [Test, Description("A yield of an Asset no bank can hold is dropped, since crediting it would write a second source of truth for a figure kept elsewhere.")]
    public async Task ShouldDropAYieldThatCannotBeBankedAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int experienceAssetId = await AddAssetAsync(context, "Knowledge.Experience.Foraging", AssetStorageScope.Player);
        int typeId = await AddTypeAsync(context, "berries", [(_berriesAssetId, _ONE_PER_UNIT, true), (experienceAssetId, _ONE_PER_UNIT, true)]);
        await AddDiscoveredInstanceAsync(context, typeId, quantityWhole: 600);

        SettlementPatch patch = (await ReadTileAsync(context)).Single();

        Assert.That(patch.Yields.Select(yield => yield.AssetId), Is.EqualTo(new[] { _berriesAssetId }).AsCollection);
    }

    [Test, Description("A Distribution's Asset no bank can hold is left out of its amounts, or one bad catalogue row would fail the Settlement's whole credit every Round.")]
    public async Task ShouldLeaveOutADistributionAssetThatCannotBeBankedAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int experienceAssetId = await AddAssetAsync(context, "Knowledge.Experience.Felling", AssetStorageScope.Player);
        int typeId = await AddTypeAsync(context, "timber", [], method: ExtractionMethod.Fell, isDistribution: true);
        int instanceId = await AddDiscoveredInstanceAsync(context, typeId, quantityWhole: null);
        await AddAmountAsync(context, instanceId, _berriesAssetId, 200_000);
        await AddAmountAsync(context, instanceId, experienceAssetId, 50_000);

        SettlementPatch patch = (await ReadTileAsync(context)).Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(patch.Amounts.Select(amount => amount.AssetId), Is.EqualTo(new[] { _berriesAssetId }).AsCollection);
            Assert.That(patch.QuantityRaw, Is.EqualTo(200_000));
        }
    }

    [Test, Description("An obsolete Asset is left out of what a patch gives while its others are still harvested, whether the patch is a Distribution or not.")]
    public async Task ShouldLeaveOutOnlyTheObsoleteAssetAsync([Values] bool isDistribution)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int typeId = await AddTypeAsync(
            context,
            "mixed",
            isDistribution ? [] : [(_berriesAssetId, _ONE_PER_UNIT, true), (_hidesAssetId, _ONE_PER_UNIT, true)],
            isDistribution: isDistribution);

        int instanceId = await AddDiscoveredInstanceAsync(context, typeId, quantityWhole: isDistribution ? null : 200);

        if (isDistribution)
        {
            await AddAmountAsync(context, instanceId, _berriesAssetId, 200_000);
            await AddAmountAsync(context, instanceId, _hidesAssetId, 50_000);
        }

        await ObsoleteAssetTestData.AddAsync(context, _GAME_ID, _PLAYER_ID, [_hidesAssetId]);

        SettlementPatch patch = (await ReadTileAsync(context)).Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(patch.Amounts.Select(amount => amount.AssetId).Concat(patch.Yields.Select(yield => yield.AssetId)), Is.EqualTo(new[] { _berriesAssetId }));
            Assert.That(patch.QuantityRaw, Is.EqualTo(200_000));
        }
    }

    [Test, Description("A non-renewable type is not harvested by a Settlement, since its rules are still to be written.")]
    public async Task ShouldSkipANonRenewableTypeAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int typeId = await AddTypeAsync(context, "flint", [(_berriesAssetId, _ONE_PER_UNIT, true)], isRenewable: false);
        await AddDiscoveredInstanceAsync(context, typeId, quantityWhole: 600);

        Assert.That(await ReadTileAsync(context), Is.Empty);
    }

    [TestCase(ExtractionMethod.Mine, Description = "Pins that a mined type is left alone, since a seam needs a mine.")]
    [TestCase(ExtractionMethod.Capture, Description = "Pins that a captured type is left alone, since taking animals alive has rules of its own.")]
    public async Task ShouldSkipATypeSettlementsDoNotWorkAsync(ExtractionMethod method)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int typeId = await AddTypeAsync(context, "horses", [(_berriesAssetId, _ONE_PER_UNIT, true)], method: method);
        await AddDiscoveredInstanceAsync(context, typeId, quantityWhole: 600);

        Assert.That(await ReadTileAsync(context), Is.Empty);
    }

    [Test, Description("A patch on a tile its type has no habitat for, such as one repainted to another biome, is skipped without stopping the others being read.")]
    public async Task ShouldSkipAPatchWithNoHabitatOnItsTileAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int strandedTypeId = await AddTypeAsync(context, "jungle-fruit", [(_berriesAssetId, _ONE_PER_UNIT, true)], habitatBiome: BiomeType.Jungle);
        int berriesTypeId = await AddTypeAsync(context, "berries", [(_berriesAssetId, _ONE_PER_UNIT, true)]);
        await AddDiscoveredInstanceAsync(context, strandedTypeId, quantityWhole: 600, slot: MapResourceInstance.MIN_SLOT);
        await AddDiscoveredInstanceAsync(context, berriesTypeId, quantityWhole: 600, slot: MapResourceInstance.MAX_SLOT);

        SettlementPatch patch = (await ReadTileAsync(context)).Single();

        Assert.That(patch.MapResourceTypeId, Is.EqualTo(berriesTypeId));
    }

    [Test, Description("A Geography-specific habitat wins over the Biome-wide one, so hilly ground grows its patches by its own values.")]
    public async Task ShouldUseTheGeographySpecificHabitatWhereOneCoversTheTileAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int typeId = await AddTypeAsync(context, "berries", [(_berriesAssetId, _ONE_PER_UNIT, true)]);
        context.MapResourceHabitats.Add(new MapResourceHabitat
        {
            MapResourceTypeId = typeId,
            BiomeTypeId = BiomeType.Grassland,
            CampaignMapGeographyTypeId = CampaignMapGeographyType.Hilly,
            MaximumQuantity = 3_000_000,
            GrowthPercentage = 0.2m
        });
        await context.SaveChangesAsync();
        await AddDiscoveredInstanceAsync(context, typeId, quantityWhole: 600);

        IReadOnlyDictionary<int, IReadOnlyList<SettlementPatch>> byTile =
            await _reader.GetPatchesAsync(context, _GAME_ID, _PLAYER_ID, [new PatchTile(_TILE_ID, BiomeType.Grassland, CampaignMapGeographyType.Hilly)]);

        Assert.That(byTile[_TILE_ID].Single().GrowthPercentage, Is.EqualTo(0.2m));
    }

    [Test, Description("A patch already worked keeps the quantity recorded then, whoever owns it now, so its strip does not shrink as it runs down.")]
    public async Task ShouldKeepTheFirstWorkedQuantityWhenThePatchHasBeenWorkedBeforeAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int typeId = await AddTypeAsync(context, "berries", [(_berriesAssetId, _ONE_PER_UNIT, true)]);
        int instanceId = await AddDiscoveredInstanceAsync(context, typeId, quantityWhole: 600);
        (await context.MapResourceInstances.SingleAsync(instance => instance.Id == instanceId)).FirstWorkedQuantity = 900_000;
        await context.SaveChangesAsync();

        Assert.That((await ReadTileAsync(context)).Single().FirstWorkedQuantityRaw, Is.EqualTo(900_000));
    }

    [Test, Description("Only the tiles asked about, in the Game asked about, are read, so one Settlement's harvest never draws on another's land.")]
    public async Task ShouldReadOnlyTheRequestedTilesOfTheGameAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int typeId = await AddTypeAsync(context, "berries", [(_berriesAssetId, _ONE_PER_UNIT, true)]);
        await AddDiscoveredInstanceAsync(context, typeId, quantityWhole: 600, tileId: _OTHER_TILE_ID);
        await AddDiscoveredInstanceAsync(context, typeId, quantityWhole: 600, gameId: _OTHER_GAME_ID);

        Assert.That(await _reader.GetPatchesAsync(context, _GAME_ID, _PLAYER_ID, [_GRASSLAND_TILE]), Is.Empty);
    }

    private async Task<IReadOnlyList<SettlementPatch>> ReadTileAsync(AscendantEmpireContext context)
    {
        IReadOnlyDictionary<int, IReadOnlyList<SettlementPatch>> byTile = await _reader.GetPatchesAsync(context, _GAME_ID, _PLAYER_ID, [_GRASSLAND_TILE]);

        return byTile.TryGetValue(_TILE_ID, out IReadOnlyList<SettlementPatch>? onTile) ? onTile : [];
    }

    private static async Task<int> AddAssetAsync(AscendantEmpireContext context, string code, AssetStorageScope storageScope = AssetStorageScope.SettlementBank)
    {
        var storageClass = new StorageClass { Code = $"{code}-store", DisplayName = "Store" };
        var metaCategory = new AssetMetaCategory { Code = $"{code}-meta", DisplayName = "Meta", SortOrder = 1, IconPath = "/icon.png" };
        context.StorageClasses.Add(storageClass);
        context.AssetMetaCategories.Add(metaCategory);
        await context.SaveChangesAsync();

        var asset = new Asset
        {
            Code = code,
            DisplayName = code,
            IconPath = "/icon.png",
            IsGradedAsset = false,
            SortOrder = 1,
            AssetMetaCategoryId = metaCategory.Id,
            StorageClassId = storageClass.Id,
            StorageScope = storageScope,
            CarryingWeight = 1_000
        };

        context.Assets.Add(asset);
        await context.SaveChangesAsync();

        return asset.Id;
    }

    /// <summary>A MapResourceType with one Grassland habitat unless told otherwise, and its yields as the Asset, its rate and whether it is on by default.</summary>
    private static async Task<int> AddTypeAsync(
        AscendantEmpireContext context,
        string code,
        IReadOnlyCollection<(int AssetId, long AmountPerUnit, bool IsEnabledByDefault)> yields,
        ExtractionMethod method = ExtractionMethod.Gather,
        bool isRenewable = true,
        bool isDistribution = false,
        bool requiresResearchToExtract = false,
        BiomeType habitatBiome = BiomeType.Grassland)
    {
        var category = new MapResourceCategory { Code = $"{code}-category", DisplayName = "Category", SortOrder = 1 };
        context.MapResourceCategories.Add(category);
        await context.SaveChangesAsync();

        var type = new MapResourceType
        {
            Code = code,
            DisplayName = code,
            MapResourceCategoryId = category.Id,
            SortOrder = 1,
            IsRenewable = isRenewable,
            IsDistribution = isDistribution,
            RequiresResearchToExtract = requiresResearchToExtract,
            ExtractionMethod = method,
            DiscoveryLikelihood = 1m,
            Habitats = [new MapResourceHabitat { BiomeTypeId = habitatBiome, MaximumQuantity = _CEILING, GrowthPercentage = _GROWTH }]
        };

        context.MapResourceTypes.Add(type);
        await context.SaveChangesAsync();

        context.MapResourceTypeYields.AddRange(yields.Select(yield => new MapResourceTypeYield
        {
            MapResourceTypeId = type.Id,
            AssetId = yield.AssetId,
            AmountPerUnit = yield.AmountPerUnit,
            IsEnabledByDefault = yield.IsEnabledByDefault
        }));

        await context.SaveChangesAsync();

        return type.Id;
    }

    private static async Task<int> AddInstanceAsync(
        AscendantEmpireContext context,
        int mapResourceTypeId,
        int? quantityWhole,
        byte slot = MapResourceInstance.MIN_SLOT,
        int tileId = _TILE_ID,
        int gameId = _GAME_ID)
    {
        var instance = new MapResourceInstance
        {
            GameId = gameId,
            CampaignMapId = tileId,
            MapResourceTypeId = mapResourceTypeId,
            Slot = slot,
            Quantity = quantityWhole is null ? null : ScaledAmount.FromWhole(quantityWhole.Value).RawValue,
            CreatedOnRound = 1
        };

        context.MapResourceInstances.Add(instance);
        await context.SaveChangesAsync();

        return instance.Id;
    }

    private static async Task<int> AddDiscoveredInstanceAsync(
        AscendantEmpireContext context,
        int mapResourceTypeId,
        int? quantityWhole,
        byte slot = MapResourceInstance.MIN_SLOT,
        int tileId = _TILE_ID,
        int gameId = _GAME_ID)
    {
        int instanceId = await AddInstanceAsync(context, mapResourceTypeId, quantityWhole, slot, tileId, gameId);

        context.PlayerKnownMapResources.Add(new PlayerKnownMapResource { GameId = gameId, PlayerId = _PLAYER_ID, MapResourceInstanceId = instanceId, DiscoveredOnRound = 1 });
        await context.SaveChangesAsync();

        return instanceId;
    }

    private static async Task AddAmountAsync(AscendantEmpireContext context, int mapResourceInstanceId, int assetId, long amount)
    {
        context.MapResourceInstanceAmounts.Add(new MapResourceInstanceAmount { GameId = _GAME_ID, MapResourceInstanceId = mapResourceInstanceId, AssetId = assetId, Amount = amount });
        await context.SaveChangesAsync();
    }

    private static async Task AddTypeKnowledgeAsync(AscendantEmpireContext context, int mapResourceTypeId, int? researchedOnRound)
    {
        context.PlayerMapResourceTypeKnowledge.Add(new PlayerMapResourceTypeKnowledge
        {
            GameId = _GAME_ID,
            PlayerId = _PLAYER_ID,
            MapResourceTypeId = mapResourceTypeId,
            FirstSeenOnRound = 1,
            ResearchedOnRound = researchedOnRound
        });

        await context.SaveChangesAsync();
    }

    private static async Task AddYieldSwitchAsync(AscendantEmpireContext context, int mapResourceTypeId, int assetId, bool isEnabled)
    {
        context.PlayerMapResourceSwitches.Add(new PlayerMapResourceSwitch
        {
            GameId = _GAME_ID,
            PlayerId = _PLAYER_ID,
            SourceType = ModifierSourceType.Technology,
            SourceId = 10,
            Kind = MapResourceSwitchKind.YieldAsset,
            MapResourceTypeId = mapResourceTypeId,
            AssetId = assetId,
            IsEnabled = isEnabled
        });

        await context.SaveChangesAsync();
    }
}
