using AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Domain.Enums.Settlements;

namespace AscendantEmpire.Tests.Features.Settlements;

/// <summary>
/// Tests for <see cref="SettlementTierRules"/>: that each foundable tier points at the action whose rules judge it and the Structure that stands for it.
/// </summary>
/// <remarks>
/// No database. This is the single join between three things that live apart - the action type, the strategy behind it, and the Structure catalogue - so what is pinned here
/// is that the join is coherent and that the other tiers are refused rather than quietly mapped to something.
/// </remarks>
[TestFixture]
internal class SettlementTierRulesTests
{
    private static IEnumerable<SettlementTier> UnfoundableTiers => Enum.GetValues<SettlementTier>().Except(SettlementTierRules.FoundableTiers);

    [Test, Description("Every tier outside the foundable set has no definition, so asking for one is a refusal rather than a missing case the handler would fall through.")]
    public void ShouldNotMapATierThatCannotBeFounded()
    {
        using (Assert.EnterMultipleScope())
        {
            foreach (SettlementTier tier in UnfoundableTiers)
            {
                Assert.That(SettlementTierRules.For(tier), Is.Null, $"{tier} cannot be founded.");
            }
        }
    }

    [Test, Description("No two foundable tiers share an action, since the handler judges a founding by the strategy that rendered its button.")]
    public void ShouldGiveEachFoundableTierItsOwnAction()
    {
        Assert.That(SettlementTierRules.FoundableTiers.Select(tier => SettlementTierRules.For(tier)!.ActionType), Is.Unique);
    }

    [Test, Description("No two tiers share a Structure code, since the code is what the map draws and the handler looks up.")]
    public void ShouldGiveEachFoundableTierItsOwnStructureCode()
    {
        string[] codes = [.. SettlementTierRules.FoundableTiers.Select(tier => SettlementTierRules.For(tier)!.StructureCode)];

        Assert.That(codes, Is.Unique);
    }

    [Test, Description("Every tier's Structure code is in the seeded catalogue, so a founding cannot fail on a code nothing writes.")]
    public void ShouldNameOnlyStructureCodesTheSeedWrites()
    {
        string[] seededCodes = [.. StructureSeedData.Build().Select(structure => structure.Code)];

        foreach (SettlementTier tier in SettlementTierRules.FoundableTiers)
        {
            Assert.That(seededCodes, Does.Contain(SettlementTierRules.For(tier)!.StructureCode));
        }
    }

    [Test, Description("Every foundable tier authors a territory radius of at least its own tile, so a new settlement always owns the ground it stands on.")]
    public void ShouldGiveEachFoundableTierATerritoryRadius()
    {
        using (Assert.EnterMultipleScope())
        {
            foreach (SettlementTier tier in SettlementTierRules.FoundableTiers)
            {
                Assert.That(SettlementTierRules.TryGetTerritoryRadius(tier, out int radius), Is.True, $"{tier} has no radius.");
                Assert.That(radius, Is.GreaterThanOrEqualTo(0), $"{tier} has a negative radius.");
            }
        }
    }

    [Test, Description("A tier with no authored radius says so rather than answering zero, which would silently give a city the territory of a camp.")]
    public void ShouldRefuseARadiusForATierThatHasNone()
    {
        using (Assert.EnterMultipleScope())
        {
            foreach (SettlementTier tier in UnfoundableTiers)
            {
                Assert.That(SettlementTierRules.TryGetTerritoryRadius(tier, out _), Is.False, $"{tier} should have no radius.");
            }
        }
    }

    [Test, Description("Construction capacity is a figure of every foundable tier, and is what the Buildings page measures the settlement's footprint against.")]
    public void ShouldGiveEachFoundableTierAConstructionCapacity()
    {
        using (Assert.EnterMultipleScope())
        {
            foreach (SettlementTier tier in SettlementTierRules.FoundableTiers)
            {
                Assert.That(SettlementTierRules.TryGetConstructionCapacity(tier, out int capacity), Is.True, $"{tier} has no construction capacity.");
                Assert.That(capacity, Is.GreaterThan(0), $"{tier} has no room to build in.");
            }
        }
    }

    [Test, Description("A tier with no authored construction capacity says so rather than answering zero.")]
    public void ShouldRefuseAConstructionCapacityForATierThatHasNone()
    {
        using (Assert.EnterMultipleScope())
        {
            foreach (SettlementTier tier in UnfoundableTiers)
            {
                Assert.That(SettlementTierRules.TryGetConstructionCapacity(tier, out _), Is.False, $"{tier} should have no construction capacity.");
            }
        }
    }

    [TestCase(-1, false, Description = "One short of twice the minimum.")]
    [TestCase(0, true, Description = "Exactly twice it, where what is left could still found another camp.")]
    [TestCase(1, true, Description = "Anything above that.")]
    [Test, Description("A camp splits off a Force holding at least twice the minimum and is consumed by anything smaller, so the boundary sits where the remainder is still a legal founding party.")]
    public void ShouldSplitACampFromAForceOfAtLeastTwiceTheMinimum(int offsetFromTwiceTheMinimum, bool expectedToSurvive)
    {
        SettlementTierDefinition camp = SettlementTierRules.For(SettlementTier.Camp)!;

        Assert.That(camp.WouldSurviveFounding((camp.MinimumTroops * 2) + offsetFromTwiceTheMinimum), Is.EqualTo(expectedToSurvive));
    }

    [Test, Description("A camp stored in another casing is still recognised as splitting from its founder, since a re-cased Structure code keeps its stored casing.")]
    public void ShouldRecogniseACampWhenItsCodeIsStoredInAnotherCasing()
    {
        Assert.That(SettlementTierRules.SplitsFromFounder(StructureSeedData.CAMP_CODE.ToUpperInvariant()), Is.True);
    }

    [Test, Description("A village consumes whoever founds it however large they are, which is the whole difference between the two tiers' founding.")]
    public void ShouldNeverLeaveAForceStandingAfterFoundingAVillage()
    {
        SettlementTierDefinition village = SettlementTierRules.For(SettlementTier.Village)!;

        Assert.Multiple(() =>
        {
            Assert.That(village.SplitsFromFounder, Is.False);
            Assert.That(village.WouldSurviveFounding(totalStrength: 1_000), Is.False);
        });
    }
}
