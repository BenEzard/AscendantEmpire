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

    [Test, Description("In any mix of Units, the lowest rank leads whole formations of one Unit Type and is filled before another is appointed, and every soldier has one direct leader.")]
    public void ShouldFillTheLowestRankWithWholeFormationsOfOneUnitType(
        [Values(1, 7, 10, 30, 44)] int formation,
        [Values(1, 2, 3)] int typeCount,
        [Values(1, 2, 3)] int unitsPerType,
        [Values(1, 2, 9)] int formationsPerUnit)
    {
        List<UnitToLead> units = BuildUnits(formation, typeCount, unitsPerType, formationsPerUnit);

        List<CommandOfficer> officers = OfficerChain.Build(DomainType.Land, _ceilings, units);

        List<CommandOfficer> lowest = officers.FindAll(officer => officer.Level == OfficerChain.LOWEST_LEVEL);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(officers.Except(lowest).SelectMany(officer => officer.Units), Is.Empty);
            Assert.That(lowest.SelectMany(officer => officer.Units).Select(led => led.Troops % formation), Is.All.Zero);
            Assert.That(lowest.Select(officer => officer.Units.Select(led => led.UnitInstance.UnitTemplateId).Distinct().Count()), Is.All.EqualTo(1));
            Assert.That(
                lowest.SelectMany(officer => officer.Units).GroupBy(led => led.UnitInstance).ToDictionary(led => led.Key, led => led.Sum(part => part.Troops)),
                Is.EquivalentTo(units.ToDictionary(unit => unit.Unit, unit => unit.Unit.InitialStrength)));

            foreach (IGrouping<int, CommandOfficer> unitType in lowest.GroupBy(officer => officer.Units.First().UnitInstance.UnitTemplateId))
            {
                int[] shares = [.. unitType.Select(officer => officer.Units.Sum(led => led.Troops))];
                Assert.That(shares, Is.All.LessThanOrEqualTo(_ceilings[0]));
                Assert.That(shares.SkipLast(1).Select(share => share + formation), Is.All.GreaterThan(_ceilings[0]), "Only the last of a type has room for another formation.");
            }
        }
    }

    [Test, Description("Higher ranks stay within their limits, lead several officers each, and end in one commander who outranks the rest and covers every counted troop, scouts included.")]
    public void ShouldEndInOneCommanderAboveTheRest(
        [Values(10, 30)] int formation,
        [Values(1, 2, 3)] int typeCount,
        [Values(1, 5, 23, 60)] int formationsPerUnit,
        [Values(0, 5, 40)] int scouts)
    {
        UnitToLead[] unled = [UnitOf(200, LeadershipModel.Unled, isCounted: false), UnitOf(scouts, LeadershipModel.Unled, isCounted: true)];
        List<UnitToLead> units = BuildUnits(formation, typeCount, unitsPerType: 1, formationsPerUnit);

        List<CommandOfficer> officers = OfficerChain.Build(DomainType.Land, _ceilings, [.. unled, .. units]);

        CommandOfficer commander = officers.Single(officer => officer.SuperiorOfficer is null);
        int countedTroops = units.Sum(unit => unit.Unit.InitialStrength) + scouts;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(officers[0], Is.SameAs(commander));
            Assert.That(CommandTroopLimits.IsWithinLimit(countedTroops, _ceilings[commander.Level - 1]), Is.True);
            Assert.That(officers.Where(officer => officer != commander).Select(officer => officer.Level < officer.SuperiorOfficer!.Level), Is.All.True);
            Assert.That(officers.SelectMany(officer => officer.Units).Select(led => led.UnitInstance).Intersect(unled.Select(unit => unit.Unit)), Is.Empty);

            foreach (CommandOfficer officer in officers.Where(officer => officer != commander && officer.Level > OfficerChain.LOWEST_LEVEL))
            {
                Assert.That(CommandTroopLimits.IsWithinLimit(CountLed(officer, officers), _ceilings[officer.Level - 1]), Is.True);
                Assert.That(officers.Count(junior => junior.SuperiorOfficer == officer), Is.GreaterThan(1), "One left over alone reports straight to the next officer up.");
            }
        }
    }

    [Test, Description("The spawn tool can ask for more than the ranks in use may lead, and the most senior of them then leads everybody.")]
    public void ShouldPutTheMostSeniorRankOverTooManyTroops([Range(1, 5)] int ranksInUse, [Values(1, 2)] int typeCount)
    {
        List<UnitToLead> units = BuildUnits(formation: 10, typeCount, unitsPerType: 1, formationsPerUnit: 1100);

        List<CommandOfficer> officers = OfficerChain.Build(DomainType.Land, _ceilings[..ranksInUse], units);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(officers.Single(officer => officer.SuperiorOfficer is null).Level, Is.EqualTo(ranksInUse));
            Assert.That(CountLed(officers[0], officers), Is.EqualTo(units.Sum(unit => unit.Unit.InitialStrength)));
        }
    }

    /// <summary>The troops led directly or through juniors.</summary>
    private static int CountLed(CommandOfficer officer, List<CommandOfficer> officers)
    {
        return officer.Units.Sum(led => led.Troops) + officers.Where(junior => junior.SuperiorOfficer == officer).Sum(junior => CountLed(junior, officers));
    }

    /// <summary>Soldiers of each type in turn, so that Units of one type are never next to each other.</summary>
    private static List<UnitToLead> BuildUnits(int formation, int typeCount, int unitsPerType, int formationsPerUnit)
    {
        return
        [
            .. Enumerable.Range(0, unitsPerType).SelectMany(_ => Enumerable.Range(1, typeCount)
                .Select(unitTemplateId => UnitOf(formation * formationsPerUnit, LeadershipModel.Commissioned, isCounted: true, unitTemplateId, formation)))
        ];
    }

    private static UnitToLead UnitOf(int troops, LeadershipModel leadershipModel, bool isCounted, int unitTemplateId = 0, int formation = 1)
    {
        var tag = new Tag { Code = "test", DisplayName = "Test", TagType = TagType.MilitaryOrganisationalGroup, LeadershipModel = leadershipModel, CountsTowardsCommandLimit = isCounted };

        return new UnitToLead(new UnitInstance { InitialStrength = troops, UnitTemplateId = unitTemplateId }, tag, DomainType.Land, formation);
    }
}
