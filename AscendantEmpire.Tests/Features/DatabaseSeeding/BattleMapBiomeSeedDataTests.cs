using System.Text.RegularExpressions;

using AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;
using AscendantEmpire.BackendContracts.BattleMapBiomes;
using AscendantEmpire.Domain.Entities.Maps.BattleMaps;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Tests.Features.DatabaseSeeding;

/// <summary>
/// Tests that the authored Battle Map Biome catalogue is internally consistent.
/// </summary>
/// <remarks>
/// No database: every check is over what <see cref="BattleMapBiomeSeedData.Build"/> returns, so an authoring mistake fails here rather than part-way through a seed run.
/// </remarks>
[TestFixture]
internal class BattleMapBiomeSeedDataTests
{
    private static readonly Regex _HTML_COLOUR = new("^#[0-9a-fA-F]{6}$");

    [Test, Description("No two rows share a type, because the upsert matches on type and the request refuses a repeat.")]
    public void ShouldGiveEveryRowAUniqueType()
    {
        BattleMapBiomeType[] duplicates = [.. BattleMapBiomeSeedData.Build()
            .GroupBy(biome => biome.BattleMapBiomeType)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)];

        Assert.That(duplicates, Is.Empty);
    }

    [Test, Description("Every campaign BiomeType has a plain row with the same number, so a tile's campaign biome can later be copied straight across.")]
    public void ShouldHaveAPlainRowForEveryCampaignBiome()
    {
        int[] seededIds = [.. BattleMapBiomeSeedData.Build().Select(biome => (int)biome.BattleMapBiomeType)];
        int[] campaignIds = [.. Enum.GetValues<BiomeType>().Select(biomeType => (int)biomeType)];

        Assert.That(campaignIds.Except(seededIds), Is.Empty);
    }

    [Test, Description("Every enum member is seeded, so no Battle Map Biome type can be placed on a tile without a row to display it.")]
    public void ShouldSeedEveryBattleMapBiomeType()
    {
        BattleMapBiomeType[] seeded = [.. BattleMapBiomeSeedData.Build().Select(biome => biome.BattleMapBiomeType)];

        Assert.That(Enum.GetValues<BattleMapBiomeType>().Except(seeded), Is.Empty);
    }

    [Test, Description("Names are unique, since two rows with one name could not be told apart in a legend or tooltip.")]
    public void ShouldGiveEveryRowAUniqueName()
    {
        string[] duplicates = [.. BattleMapBiomeSeedData.Build()
            .GroupBy(biome => biome.Name, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)];

        Assert.That(duplicates, Is.Empty);
    }

    [Test, Description("Every name and icon fits its column and every colour is #rrggbb, so the seed fails here rather than at insert or render time.")]
    public void ShouldKeepEveryValueWithinItsColumnAndFormat()
    {
        IReadOnlyCollection<UpsertBattleMapBiomeDto> biomes = BattleMapBiomeSeedData.Build();

        using (Assert.EnterMultipleScope())
        {
            foreach (UpsertBattleMapBiomeDto biome in biomes)
            {
                Assert.That(biome.Name, Is.Not.Empty.And.Length.LessThanOrEqualTo(BattleMapBiome.NAME_MAX_LENGTH), biome.BattleMapBiomeType.ToString());
                Assert.That(biome.MapEditorHtmlColor, Does.Match(_HTML_COLOUR), biome.BattleMapBiomeType.ToString());

                if (biome.MapEditorIcon is not null)
                {
                    Assert.That(biome.MapEditorIcon, Is.Not.Empty.And.Length.LessThanOrEqualTo(BattleMapBiome.MAP_EDITOR_ICON_MAX_LENGTH), biome.BattleMapBiomeType.ToString());
                }
            }
        }
    }
}
