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
/// Tests for <see cref="PlayerLabourRequirementReader"/>: that it applies the right labour modifiers to the right biome for the right Player.
/// </summary>
/// <remarks>
/// On the in-memory tier: LINQ reads only. The formula, rounding and floor included, is covered without a database in <c>LabourRequirementCalculatorTests</c>.
/// Grassland needs 40 and Forest 50. Nothing checks the Players exist, so no Game or Player rows are seeded.
/// </remarks>
[TestFixture]
internal class PlayerLabourRequirementReaderTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 2;
    private const int _OTHER_PLAYER_ID = 3;

    private readonly PlayerLabourRequirementReader _reader = new();

    [SetUp]
    public async Task SeedBiomesAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.CampaignBiomes.AddRange(BuildBiome(BiomeType.Grassland, labourRequirement: 40), BuildBiome(BiomeType.Forest, labourRequirement: 50));

        await context.SaveChangesAsync();
    }

    [Test, Description("A Player holding no modifiers needs each biome's base requirement.")]
    public async Task ShouldReturnTheBaseRequirementsWhenThePlayerHoldsNoModifiersAsync()
    {
        PlayerLabourRequirements requirements = await ReadAsync(_PLAYER_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(requirements.GetRequirement(BiomeType.Grassland), Is.EqualTo(40));
            Assert.That(requirements.GetRequirement(BiomeType.Forest), Is.EqualTo(50));
        }
    }

    [Test, Description("A biome modifier applies to its own biome only, so -25% Grassland lowers Grassland to 30 and leaves Forest at 50.")]
    public async Task ShouldApplyABiomeModifierToThatBiomeOnlyAsync()
    {
        await AddModifierAsync(_PLAYER_ID, sourceId: 10, BiomeType.Grassland, percent: -25);

        PlayerLabourRequirements requirements = await ReadAsync(_PLAYER_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(requirements.GetRequirement(BiomeType.Grassland), Is.EqualTo(30));
            Assert.That(requirements.GetRequirement(BiomeType.Forest), Is.EqualTo(50));
        }
    }

    [Test, Description("An every-biome modifier adds to each biome's own, so -10% everywhere and -10% Forest lower Forest to 40 and Grassland to 36.")]
    public async Task ShouldAddTheEveryBiomeModifierToEachBiomesOwnAsync()
    {
        await AddModifierAsync(_PLAYER_ID, sourceId: 10, biome: null, percent: -10);
        await AddModifierAsync(_PLAYER_ID, sourceId: 11, BiomeType.Forest, percent: -10);

        PlayerLabourRequirements requirements = await ReadAsync(_PLAYER_ID);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(requirements.GetRequirement(BiomeType.Grassland), Is.EqualTo(36));
            Assert.That(requirements.GetRequirement(BiomeType.Forest), Is.EqualTo(40));
        }
    }

    [Test, Description("Another Player's modifiers never reach this Player, since each Player's technology is their own.")]
    public async Task ShouldIgnoreAnotherPlayersModifiersAsync()
    {
        await AddModifierAsync(_OTHER_PLAYER_ID, sourceId: 10, BiomeType.Grassland, percent: -50);

        PlayerLabourRequirements requirements = await ReadAsync(_PLAYER_ID);

        Assert.That(requirements.GetRequirement(BiomeType.Grassland), Is.EqualTo(40));
    }

    [Test, Description("A biome with no catalogue row needs the minimum, so a tile is never unworkable for want of catalogue data.")]
    public async Task ShouldAnswerTheMinimumWhenTheBiomeIsNotInTheCatalogueAsync()
    {
        PlayerLabourRequirements requirements = await ReadAsync(_PLAYER_ID);

        Assert.That(requirements.GetRequirement(BiomeType.Jungle), Is.EqualTo(LabourRequirementCalculator.MINIMUM_REQUIREMENT));
    }

    private async Task<PlayerLabourRequirements> ReadAsync(int playerId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await _reader.GetRequirementsAsync(context, playerId);
    }

    private async Task AddModifierAsync(int playerId, int sourceId, BiomeType? biome, int percent)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerLabourModifiers.Add(new PlayerLabourModifier
        {
            GameId = _GAME_ID,
            PlayerId = playerId,
            SourceType = ModifierSourceType.Technology,
            SourceId = sourceId,
            BiomeTypeId = biome,
            PercentValue = ScaledPercent.FromWholePercent(percent).RawValue
        });

        await context.SaveChangesAsync();
    }

    private static CampaignBiome BuildBiome(BiomeType biomeType, int labourRequirement)
    {
        return new CampaignBiome
        {
            BiomeTypeId = biomeType,
            Name = biomeType.ToString(),
            MovementCost = 1m,
            IsTraversable = true,
            MapEditorHtmlColor = "#000000",
            LabourRequirement = labourRequirement
        };
    }
}
