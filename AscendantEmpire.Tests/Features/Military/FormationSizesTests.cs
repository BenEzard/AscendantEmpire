using AscendantEmpire.Application.Features.Military;
using AscendantEmpire.BackendContracts.Military.GetOrganisationStructure;

namespace AscendantEmpire.Tests.Features.Military;

/// <summary>
/// Unit tests for <see cref="FormationSizes"/>.
/// </summary>
internal class FormationSizesTests
{
    [Test, Description("A tier can be fielded only when the ranks allow its depth and every officer up to it can lead a formation, since each tier contains the ones below.")]
    public void ShouldStopAtTheFirstTierThePlayerCannotField([Range(1, 3)] int maxTiers, [Values(9, 10, null)] int? firstRankMaximum, [Values(49, 50, null)] int? secondRankMaximum)
    {
        List<int> sizes = FormationSizes.For(BuildStructure(maxTiers, [firstRankMaximum, secondRankMaximum, null], multipliers: [10, 5, 2]));

        int fieldableTiers = firstRankMaximum < 10 ? 0 : secondRankMaximum < 50 ? 1 : 3;
        Assert.That(sizes, Is.EqualTo(new[] { 10, 50, 100 }.Take(Math.Min(fieldableTiers, maxTiers))));
    }

    [Test, Description("A tier too large for an int is left out rather than wrapping round to a size that looks legal.")]
    public void ShouldNotWrapAnOversizedFormation()
    {
        List<int> sizes = FormationSizes.For(BuildStructure(maxTiers: 2, rankMaxSoldiers: [], multipliers: [100_000, 100_000]));

        Assert.That(sizes, Is.EqualTo(new[] { 100_000 }));
    }

    private static OrganisationStructureView BuildStructure(int maxTiers, int?[] rankMaxSoldiers, int[] multipliers)
    {
        return new OrganisationStructureView
        {
            TagId = 1,
            TagCode = "infantry",
            TagDisplayName = "Infantry",
            MaxTiers = maxTiers,
            RankTitles = [],
            RankMaxSoldiers = rankMaxSoldiers,
            IsDefault = true,
            Tiers = [.. multipliers.Select((multiplier, index) => new OrganisationTierView { TierIndex = index + 1, Name = $"Tier {index + 1}", NamePlural = null, Multiplier = multiplier })]
        };
    }
}
