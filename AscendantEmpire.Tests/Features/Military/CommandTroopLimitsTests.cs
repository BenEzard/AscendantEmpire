using AscendantEmpire.Application.Features.Military;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.UnitDesigns;

namespace AscendantEmpire.Tests.Features.Military;

/// <summary>
/// Unit tests for <see cref="CommandTroopLimits"/>.
/// </summary>
internal class CommandTroopLimitsTests
{
    [Test, Description("The highest rank held sets the limit, and a fleet of two domains is held to the lower one. Only the top rank in both leaves it unlimited.")]
    public void ShouldTakeTheLowestLimitOfTheHighestRankInEachDomain([Range(1, 6)] int shipRank, [Range(1, 6)] int submarineRank)
    {
        int? limit = CommandTroopLimits.GetLimit([CeilingsUpTo(DomainType.Water, shipRank), CeilingsUpTo(DomainType.BelowWater, submarineRank)]);

        // Ceilings rise with rank, so the lower rank has the lower limit.
        Assert.That(limit, Is.EqualTo(CeilingsUpTo(DomainType.Water, Math.Min(shipRank, submarineRank))[^1]));
    }

    [Test, Description("Only the tag's own setting leaves a Unit out, so an unled Unit counts like a commissioned one unless it is exempt.")]
    public void ShouldCountEveryUnitWhoseTagIsNotExempt(
        [Values] LeadershipModel countedModel,
        [Values] bool isFirstCounted,
        [Values] bool isSecondCounted,
        [Values] bool isThirdCounted)
    {
        long counted = CommandTroopLimits.CountTroops(
        [
            (BuildTag(isFirstCounted, countedModel), 1),
            (BuildTag(isSecondCounted, countedModel), 20),
            (BuildTag(isThirdCounted, countedModel), 300)
        ]);

        Assert.That(counted, Is.EqualTo((isFirstCounted ? 1 : 0) + (isSecondCounted ? 20 : 0) + (isThirdCounted ? 300 : 0)));
    }

    [Test, Description("The whole Command shares one limit: it can be filled exactly, one more formation or scout is too many, and exempt troops never use it up.")]
    public void ShouldHoldTheWholeCommandToOneLimit([Values(5, 10, 22, 44)] int formationSize, [Values(44, 220)] int limit, [Values(0, 200)] int exemptTroops)
    {
        Tag soldiers = BuildTag(isCounted: true, LeadershipModel.Commissioned);
        Tag scouts = BuildTag(isCounted: true, LeadershipModel.Unled);
        Tag settlers = BuildTag(isCounted: false, LeadershipModel.Unled);

        List<(Tag? OrganisationTag, int Troops)> fullOfFormations =
        [
            .. Enumerable.Repeat<(Tag?, int)>((soldiers, formationSize), limit / formationSize),
            (settlers, exemptTroops)
        ];

        List<(Tag? OrganisationTag, int Troops)> exactlyFull = [.. fullOfFormations, (scouts, limit % formationSize)];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(IsWithinLimit(exactlyFull, limit), Is.True);
            Assert.That(IsWithinLimit([.. exactlyFull, (scouts, 1)], limit), Is.False);
            Assert.That(IsWithinLimit([.. fullOfFormations, (soldiers, formationSize)], limit), Is.False);
            Assert.That(IsWithinLimit([.. exactlyFull, (soldiers, int.MaxValue)], limit: null), Is.True, "The top rank has no limit.");
        }
    }

    [Test, Description("A commissioned Unit can be any whole number of the Player's own smallest formation up to the limit, and has no size at all when that formation is over it.")]
    public void ShouldAllowEveryWholeNumberOfTheSmallestFormationUpToTheLimit([Values(1, 5, 10, 15, 44, 50)] int smallestFormation, [Values(44, 220, null)] int? limit)
    {
        const int LARGEST_TRIED = 500;

        IEnumerable<int> allowed = Enumerable.Range(-smallestFormation, LARGEST_TRIED + smallestFormation + 1)
            .Where(troops => CommandTroopLimits.IsCommissionedSizeAllowed(troops, smallestFormation, limit));

        IEnumerable<int> expected = Enumerable.Range(1, (limit ?? LARGEST_TRIED) / smallestFormation).Select(formations => formations * smallestFormation);

        Assert.That(allowed, Is.EqualTo(expected));
    }

    private static bool IsWithinLimit(IEnumerable<(Tag? OrganisationTag, int Troops)> units, int? limit)
    {
        return CommandTroopLimits.IsWithinLimit(CommandTroopLimits.CountTroops(units), limit);
    }

    private static List<int?> CeilingsUpTo(DomainType domain, int highestRank)
    {
        return [.. MilitaryOrganisationDefaults.RanksForDomain(domain).Take(highestRank).Select(rank => rank.MaxSoldiers)];
    }

    /// <summary>An exempt tag is always unled, as no other may be.</summary>
    private static Tag BuildTag(bool isCounted, LeadershipModel countedModel)
    {
        return new Tag
        {
            Code = "organisation",
            DisplayName = "Organisation",
            TagType = TagType.MilitaryOrganisationalGroup,
            LeadershipModel = isCounted ? countedModel : LeadershipModel.Unled,
            CountsTowardsCommandLimit = isCounted
        };
    }
}
