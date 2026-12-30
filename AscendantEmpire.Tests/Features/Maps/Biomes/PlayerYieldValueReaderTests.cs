using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.Biomes.Classes;
using AscendantEmpire.Application.Features.Maps.Biomes.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Modifiers;

namespace AscendantEmpire.Tests.Features.Maps.Biomes;

/// <summary>
/// Tests for <see cref="PlayerYieldValueReader"/>: that it applies the right modifiers to the right biome values for the right Player.
/// </summary>
/// <remarks>
/// <para>
/// On the in-memory tier. The reader uses only LINQ reads, with no raw SQL, bulk updates or transactions. The formula itself, floors included, is covered without a
/// database in <c>YieldValueCalculatorTests</c>.
/// </para>
/// <para>
/// The catalogue has two biomes: Grassland (Forage 400, Hunt 100, no Fish, Fodder 1,000, Wood 4, Stone 4, Bone 4) and Forest (Forage 300, Hunt 150, no Fish,
/// Fodder 100, Wood 10, Stone 2, no Bone). Player 2 is the Player being read about; Player 3 is anyone else. Nothing checks the Players exist, so no Game or Player
/// rows are seeded.
/// </para>
/// </remarks>
[TestFixture]
internal class PlayerYieldValueReaderTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 2;
    private const int _OTHER_PLAYER_ID = 3;

    /// <summary>Distinct source ids, so no two seeded modifiers could ever share a unique key.</summary>
    private const int _FIRST_SOURCE_ID = 10;
    private const int _SECOND_SOURCE_ID = 11;

    private readonly PlayerYieldValueReader _reader = new();

    [SetUp]
    public async Task SeedBiomesAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.CampaignBiomes.AddRange(
            BuildBiome(BiomeType.Grassland, "Grassland", forage: 400, hunt: 100, fodder: 1_000, wood: 4, stone: 4, bone: 4),
            BuildBiome(BiomeType.Forest, "Forest", forage: 300, hunt: 150, fodder: 100, wood: 10, stone: 2, bone: null));

        await context.SaveChangesAsync();
    }

    [Test, Description("A Player holding no modifiers gets every biome's base values, since every Player starts from the same biome values.")]
    public async Task ShouldReturnTheBaseValuesWhenThePlayerHoldsNoModifiersAsync()
    {
        PlayerYieldValues values = await ReadValuesAsync(_PLAYER_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(values.GetValue(BiomeType.Grassland, TileResource.Forage), Is.EqualTo(ScaledAmount.FromWhole(400)));
            Assert.That(values.GetValue(BiomeType.Grassland, TileResource.Hunt), Is.EqualTo(ScaledAmount.FromWhole(100)));
            Assert.That(values.GetValue(BiomeType.Grassland, TileResource.Fodder), Is.EqualTo(ScaledAmount.FromWhole(1_000)));
            Assert.That(values.GetValue(BiomeType.Forest, TileResource.Forage), Is.EqualTo(ScaledAmount.FromWhole(300)));
        }
    }

    [Test, Description("The materials are read beside the foods, so one reader gives the whole yield of a tile.")]
    public async Task ShouldReturnTheMaterialValuesBesideTheFoodValuesAsync()
    {
        PlayerYieldValues values = await ReadValuesAsync(_PLAYER_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(values.GetValue(BiomeType.Forest, TileResource.Wood), Is.EqualTo(ScaledAmount.FromWhole(10)));
            Assert.That(values.GetValue(BiomeType.Forest, TileResource.Stone), Is.EqualTo(ScaledAmount.FromWhole(2)));
            Assert.That(values.GetValue(BiomeType.Forest, TileResource.Bone), Is.Null, "A material the biome does not have reads as null.");
            Assert.That(values.GetValue(BiomeType.Grassland, MaterialResource.Stone), Is.EqualTo(ScaledAmount.FromWhole(4)), "The material subset reads the same value.");
        }
    }

    [Test, Description("A material modifier raises its own material and no other, so +900% Stone reads as ten times the base while Wood stays put.")]
    public async Task ShouldApplyAMaterialModifierToTheMaterialAsync()
    {
        await SeedModifiersAsync(BuildModifier(_PLAYER_ID, _FIRST_SOURCE_ID, TileResource.Stone, biome: null, flatWhole: 0, percentWhole: 900));

        PlayerYieldValues values = await ReadValuesAsync(_PLAYER_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(values.GetValue(BiomeType.Forest, TileResource.Stone), Is.EqualTo(ScaledAmount.FromWhole(20)));
            Assert.That(values.GetValue(BiomeType.Forest, TileResource.Wood), Is.EqualTo(ScaledAmount.FromWhole(10)), "Another material is untouched.");
        }
    }

    [Test, Description("River Fish has modifiers of its own: +20% takes 23 to 27.6, while a modifier on plain Fish does not touch it.")]
    public async Task ShouldRaiseRiverFishByItsOwnModifiersOnlyAsync()
    {
        await SeedModifiersAsync(
            BuildModifier(_PLAYER_ID, _FIRST_SOURCE_ID, TileResource.RiverFish, biome: null, flatWhole: 0, percentWhole: 20),
            BuildModifier(_PLAYER_ID, _SECOND_SOURCE_ID, TileResource.Fish, biome: null, flatWhole: 0, percentWhole: 50));

        PlayerYieldValues values = await ReadValuesAsync(_PLAYER_ID);

        Assert.That(values.GetValue(BiomeType.Grassland, TileResource.RiverFish), Is.EqualTo(ScaledAmount.FromDecimal(27.6m)));
    }

    [Test, Description("A modifier with no biome applies to every biome, which is what lets one tech advance raise a resource empire-wide in a single row.")]
    public async Task ShouldApplyAnAllBiomesModifierToEveryBiomeAsync()
    {
        await SeedModifiersAsync(BuildModifier(_PLAYER_ID, _FIRST_SOURCE_ID, TileResource.Forage, biome: null, flatWhole: 50, percentWhole: 0));

        PlayerYieldValues values = await ReadValuesAsync(_PLAYER_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(values.GetValue(BiomeType.Grassland, TileResource.Forage), Is.EqualTo(ScaledAmount.FromWhole(450)));
            Assert.That(values.GetValue(BiomeType.Forest, TileResource.Forage), Is.EqualTo(ScaledAmount.FromWhole(350)));
        }
    }

    [Test, Description("A modifier naming a biome and a resource changes only that value, leaving other biomes and the biome's other resources at their base.")]
    public async Task ShouldApplyABiomeModifierOnlyToThatBiomeAndResourceAsync()
    {
        await SeedModifiersAsync(BuildModifier(_PLAYER_ID, _FIRST_SOURCE_ID, TileResource.Hunt, BiomeType.Grassland, flatWhole: 100, percentWhole: 0));

        PlayerYieldValues values = await ReadValuesAsync(_PLAYER_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(values.GetValue(BiomeType.Grassland, TileResource.Hunt), Is.EqualTo(ScaledAmount.FromWhole(200)));
            Assert.That(values.GetValue(BiomeType.Forest, TileResource.Hunt), Is.EqualTo(ScaledAmount.FromWhole(150)), "Another biome is untouched.");
            Assert.That(values.GetValue(BiomeType.Grassland, TileResource.Forage), Is.EqualTo(ScaledAmount.FromWhole(400)), "Another resource is untouched.");
        }
    }

    [Test, Description("Percentages from several sources add together before being applied once to the base: +10% and +20% of 400 is 520, where compounding would give 528.")]
    public async Task ShouldAddPercentagesTogetherRatherThanCompoundingThemAsync()
    {
        await SeedModifiersAsync(
            BuildModifier(_PLAYER_ID, _FIRST_SOURCE_ID, TileResource.Forage, biome: null, flatWhole: 0, percentWhole: 10),
            BuildModifier(_PLAYER_ID, _SECOND_SOURCE_ID, TileResource.Forage, BiomeType.Grassland, flatWhole: 0, percentWhole: 20));

        PlayerYieldValues values = await ReadValuesAsync(_PLAYER_ID);

        Assert.That(values.GetValue(BiomeType.Grassland, TileResource.Forage), Is.EqualTo(ScaledAmount.FromWhole(520)));
    }

    [Test, Description("One modifier can carry both parts, and both are applied: +25% of 400 and +50 is 550.")]
    public async Task ShouldApplyBothPartsWhenOneModifierCarriesAFlatAndAPercentageAmountAsync()
    {
        await SeedModifiersAsync(BuildModifier(_PLAYER_ID, _FIRST_SOURCE_ID, TileResource.Forage, BiomeType.Grassland, flatWhole: 50, percentWhole: 25));

        PlayerYieldValues values = await ReadValuesAsync(_PLAYER_ID);

        Assert.That(values.GetValue(BiomeType.Grassland, TileResource.Forage), Is.EqualTo(ScaledAmount.FromWhole(550)));
    }

    [Test, Description("A resource the biome does not have stays null even under a modifier naming it, because null means it can never gain a value.")]
    public async Task ShouldKeepANullBaseNullWhenAModifierNamesItAsync()
    {
        await SeedModifiersAsync(BuildModifier(_PLAYER_ID, _FIRST_SOURCE_ID, TileResource.Fish, biome: null, flatWhole: 10, percentWhole: 0));

        PlayerYieldValues values = await ReadValuesAsync(_PLAYER_ID);

        Assert.That(values.GetValue(BiomeType.Grassland, TileResource.Fish), Is.Null);
    }

    [Test, Description("Another Player's modifiers are ignored, because each Player's values are their own and must not leak into anyone else's.")]
    public async Task ShouldIgnoreAnotherPlayersModifiersAsync()
    {
        await SeedModifiersAsync(BuildModifier(_OTHER_PLAYER_ID, _FIRST_SOURCE_ID, TileResource.Forage, biome: null, flatWhole: 50, percentWhole: 0));

        PlayerYieldValues values = await ReadValuesAsync(_PLAYER_ID);

        Assert.That(values.GetValue(BiomeType.Grassland, TileResource.Forage), Is.EqualTo(ScaledAmount.FromWhole(400)));
    }

    [Test, Description("A biome with no catalogue row has no resources at all, so its values read as null rather than as zero food.")]
    public async Task ShouldReturnNullWhenTheBiomeHasNoCatalogueRowAsync()
    {
        PlayerYieldValues values = await ReadValuesAsync(_PLAYER_ID);

        Assert.That(values.GetValue(BiomeType.Desert, TileResource.Forage), Is.Null);
    }

    private async Task<PlayerYieldValues> ReadValuesAsync(int playerId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await _reader.GetValuesAsync(context, playerId);
    }

    private async Task SeedModifiersAsync(params PlayerYieldModifier[] modifiers)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerYieldModifiers.AddRange(modifiers);
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// A biome with the given values, in whole numbers, 23 river Fish and no Fish of its own.
    /// </summary>
    private static CampaignBiome BuildBiome(BiomeType biomeType, string name, int forage, int hunt, int fodder, int wood, int stone, int? bone)
    {
        return new CampaignBiome
        {
            BiomeTypeId = biomeType,
            Name = name,
            MovementCost = 1m,
            IsTraversable = true,
            MapEditorHtmlColor = "#7cb342",
            BaseForageValue = ScaledAmount.FromWhole(forage).RawValue,
            BaseHuntValue = ScaledAmount.FromWhole(hunt).RawValue,
            BaseFishValue = null,
            BaseRiverFishValue = ScaledAmount.FromWhole(23).RawValue,
            BaseFodderValue = ScaledAmount.FromWhole(fodder).RawValue,
            BaseWoodValue = ScaledAmount.FromWhole(wood).RawValue,
            BaseStoneValue = ScaledAmount.FromWhole(stone).RawValue,
            BaseBoneValue = bone is null ? null : ScaledAmount.FromWhole(bone.Value).RawValue
        };
    }

    /// <summary>
    /// A Technology modifier, with its amounts given as a whole number and a whole percentage.
    /// </summary>
    private static PlayerYieldModifier BuildModifier(int playerId, int sourceId, TileResource resource, BiomeType? biome, int flatWhole, int percentWhole)
    {
        return new PlayerYieldModifier
        {
            GameId = _GAME_ID,
            PlayerId = playerId,
            SourceType = ModifierSourceType.Technology,
            SourceId = sourceId,
            Resource = resource,
            BiomeTypeId = biome,
            FlatValue = ScaledAmount.FromWhole(flatWhole).RawValue,
            PercentValue = ScaledPercent.FromWholePercent(percentWhole).RawValue
        };
    }
}
