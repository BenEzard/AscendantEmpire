using AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;

namespace AscendantEmpire.Tests.Features.Maps.BattleMaps;

/// <summary>
/// Tests for the seed a Battle Map's landscape is generated from.
/// </summary>
[TestFixture]
internal class BattleMapSeedTests
{
    [Test, Description("The campaign map's own seed and the game's both count, so two games on one map get different battlefields.")]
    public void TemplateAndGameSeedsAreCombined()
    {
        Assert.That(BattleMapSeed.Combine("""{"seed":"6"}""", generationSeed: 3), Is.EqualTo(5));
    }

    [TestCase("{}", Description = "A hand-drawn map has no seed, and battles on it must still generate.")]
    [TestCase(null, Description = "A map with no properties at all counts as having no seed.")]
    [TestCase("", Description = "Empty properties count as having no seed.")]
    [TestCase("not json", Description = "Unreadable properties count as having no seed instead of failing the battle.")]
    [TestCase("""{"seed":"abc"}""", Description = "A seed that is not a number counts as no seed.")]
    public void MissingTemplateSeedLeavesTheGameSeed(string? propertiesJson)
    {
        Assert.That(BattleMapSeed.Combine(propertiesJson, generationSeed: 3), Is.EqualTo(3));
    }
}
