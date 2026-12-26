using AscendantEmpire.Application.Features.Military;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Tests.Features.Military;

/// <summary>
/// Tests the military organisation defaults' pure arithmetic, which needs no database.
/// </summary>
internal class MilitaryOrganisationDefaultsTests
{
    #region Tier depth

    [TestCase(0, 1, Description = "A ladder with nothing unlocked still fields one bottom tier, because a cap of zero would refuse every structure a player could author.")]
    [TestCase(1, 1, Description = "One unlocked level fields a single bottom tier, which is what a new player starts with.")]
    [TestCase(2, 2, Description = "Earning a level adds exactly one tier, so the second level is not an inert reward.")]
    [TestCase(3, 3, Description = "Tier N is commanded by a Rank-N officer, so each unlocked level fields its own tier.")]
    [TestCase(6, 5, Description = "The top rank commands a Command rather than a tier of its own, so depth stops below the ladder's height.")]
    [TestCase(7, 5, Description = "A count above the ladder's height is clamped rather than trusted.")]
    public void ShouldMapUnlockedRankCountToTierDepth(int unlockedInUseRankCount, int expectedMaxTiers)
    {
        int maxTiers = MilitaryOrganisationDefaults.MaxTiersForRankCount(unlockedInUseRankCount);

        Assert.That(maxTiers, Is.EqualTo(expectedMaxTiers));
    }

    #endregion

    #region Authored shapes

    /// <remarks>
    /// Rank ceilings are shared across domains, so the Land ladder stands for all of them.
    /// </remarks>
    [Test, Description("Every authored default shape fits its rank ceilings even with tier 1 raised to its maximum, so changing the base alone never overfills a higher tier.")]
    public void ShouldKeepEveryAuthoredShapeWithinItsRankCeilingsWhenTierOneIsAtItsMaximum()
    {
        IReadOnlyList<int?> ceilings = CeilingsForDomain(DomainType.Land);

        Assert.That(
            MilitaryOrganisationDefaults.SeededDomains.All(domain => CeilingsForDomain(domain).SequenceEqual(ceilings)),
            Is.True,
            "Ceilings differ between domains, so the Land ladder no longer stands for all of them.");
        Assert.That(MilitaryOrganisationDefaults.AuthoredStructureTagCodes, Does.Contain("ranged"), "The authored shapes went unchecked.");

        List<(string Name, IReadOnlyList<MilitaryOrganisationDefaults.TierDefault> Tiers)> shapes = MilitaryOrganisationDefaults.AuthoredStructureTagCodes
            .Select(code => (code, MilitaryOrganisationDefaults.StructureTiersForTag(code)))
            .Append(("fallback", MilitaryOrganisationDefaults.DefaultStructureTiers))
            .ToList();

        foreach ((string name, IReadOnlyList<MilitaryOrganisationDefaults.TierDefault> tiers) in shapes)
        {
            long size = 1;
            foreach (MilitaryOrganisationDefaults.TierDefault tier in tiers.OrderBy(tier => tier.TierIndex))
            {
                size *= tier.TierIndex == 1 ? Math.Max(tier.Multiplier, ceilings[0] ?? 0) : tier.Multiplier;
                int? ceiling = ceilings[tier.TierIndex - 1];

                Assert.That(ceiling is null || size <= ceiling, Is.True, $"Shape '{name}' tier {tier.TierIndex} compounds to {size}, past its ceiling of {ceiling}.");
            }
        }
    }

    #endregion

    #region Helpers

    private static List<int?> CeilingsForDomain(DomainType domain)
    {
        return MilitaryOrganisationDefaults.RanksForDomain(domain)
            .OrderBy(rank => rank.Level)
            .Select(rank => rank.MaxSoldiers)
            .ToList();
    }

    #endregion
}
