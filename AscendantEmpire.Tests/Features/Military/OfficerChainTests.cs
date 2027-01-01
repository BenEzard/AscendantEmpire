using AscendantEmpire.Application.Features.Military;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.UnitDesigns;

namespace AscendantEmpire.Tests.Features.Military;

/// <summary>
/// Unit tests for <see cref="OfficerChain"/>.
/// </summary>
internal class OfficerChainTests
{
    private static readonly int?[] _ceilings = [.. MilitaryOrganisationDefaults.RanksForDomain(DomainType.Land).Select(rank => rank.MaxSoldiers)];
    private static readonly int[] _troopsAroundEveryLimit = [1, .. _ceilings.OfType<int>().SelectMany(limit => new[] { limit - 1, limit, limit + 1, limit * 2 })];

    [Test, Description("At every limit the commander has the lowest rank that covers the Command, and each officer over the next rank's limit has just enough juniors of that rank.")]
    public void ShouldGiveEveryOfficerTheFewestJuniorsThatCanLeadTheirTroops(
        [ValueSource(nameof(_troopsAroundEveryLimit))] int troops,
        [Range(1, 6)] int ranksInUse,
        [Values(1, 2, 3)] int unitCount)
    {
        int?[] ceilings = _ceilings[..ranksInUse];

        List<CommandOfficer> officers = OfficerChain.Build(DomainType.Land, ceilings, Divide(troops, unitCount));

        using (Assert.EnterMultipleScope())
        {
            int lowestCovering = Array.FindIndex(ceilings, ceiling => ceiling is null || troops <= ceiling) + 1;
            Assert.That(officers[0].Level, Is.EqualTo(lowestCovering == 0 ? ranksInUse : lowestCovering));
            Assert.That(officers.Count(officer => officer.SuperiorOfficer is null), Is.EqualTo(1));
            Assert.That(CountLed(officers[0], officers), Is.EqualTo(troops), "Every counted troop has exactly one direct leader.");

            foreach (CommandOfficer officer in officers)
            {
                List<CommandOfficer> juniors = officers.FindAll(junior => junior.SuperiorOfficer == officer);
                int led = CountLed(officer, officers);
                int? juniorCeiling = officer.Level == 1 ? null : ceilings[officer.Level - 2];
                int expectedJuniors = juniorCeiling is int ceiling && led > ceiling ? (led + ceiling - 1) / ceiling : 0;

                Assert.That(juniors, Has.Count.EqualTo(expectedJuniors));
                Assert.That(juniors.Select(junior => junior.Level), Is.All.EqualTo(officer.Level - 1));
                Assert.That(juniors.Select(junior => CountLed(junior, officers)).DefaultIfEmpty().Max() - juniors.Select(junior => CountLed(junior, officers)).DefaultIfEmpty().Min(), Is.LessThanOrEqualTo(1));
            }
        }
    }

    [Test, Description("The chain depends on the troops alone, so neither how they are divided into Units nor exempt settlers beside them change it, and nobody leads the settlers.")]
    public void ShouldGiveTheSameTroopsTheSameChain([ValueSource(nameof(_troopsAroundEveryLimit))] int troops, [Values(2, 3, 7)] int unitCount, [Values] bool hasSettlers)
    {
        UnitToLead settlers = UnitOf(200, LeadershipModel.Unled, isCounted: false);

        List<CommandOfficer> whole = OfficerChain.Build(DomainType.Land, _ceilings, Divide(troops, 1));
        List<CommandOfficer> divided = OfficerChain.Build(DomainType.Land, _ceilings, hasSettlers ? [settlers, .. Divide(troops, unitCount)] : Divide(troops, unitCount));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(divided.Select(Describe), Is.EqualTo(whole.Select(Describe)));
            Assert.That(divided.SelectMany(officer => officer.Units).Select(led => led.UnitInstance), Has.None.SameAs(settlers.Unit));
        }

        static (int, int?, int) Describe(CommandOfficer officer)
        {
            return (officer.Level, officer.SuperiorOfficer?.Level, officer.Units.Sum(led => led.Troops));
        }
    }

    /// <summary>The troops led directly or through juniors.</summary>
    private static int CountLed(CommandOfficer officer, List<CommandOfficer> officers)
    {
        return officer.Units.Sum(led => led.Troops) + officers.Where(junior => junior.SuperiorOfficer == officer).Sum(junior => CountLed(junior, officers));
    }

    /// <summary>Soldiers in this many Units, as uneven as they can be without leaving one empty.</summary>
    private static List<UnitToLead> Divide(int troops, int unitCount)
    {
        int smallUnits = Math.Min(unitCount, troops) - 1;

        return [.. Enumerable.Repeat(1, smallUnits).Append(troops - smallUnits).Select(size => UnitOf(size, LeadershipModel.Commissioned, isCounted: true))];
    }

    private static UnitToLead UnitOf(int troops, LeadershipModel leadershipModel, bool isCounted)
    {
        var tag = new Tag { Code = "test", DisplayName = "Test", TagType = TagType.MilitaryOrganisationalGroup, LeadershipModel = leadershipModel, CountsTowardsCommandLimit = isCounted };

        return new UnitToLead(new UnitInstance { InitialStrength = troops }, tag, DomainType.Land);
    }
}
