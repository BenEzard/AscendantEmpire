using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.UnitDesigns;

namespace AscendantEmpire.Application.Features.Military;

/// <summary>A new Unit, with what decides who leads it.</summary>
/// <param name="MovementDomain">The domain its design moves in, which can differ from that of its organisation tag.</param>
internal sealed record UnitToLead(UnitInstance Unit, Tag? OrganisationTag, DomainType MovementDomain);

/// <summary>
/// Works out the chain of officers a new Command is led by.
/// </summary>
/// <remarks>
/// The rules are in <c>docs/design/units/military-organisation.md</c>, "Officer". The client works out the same chain before a Command exists, in <c>officerChain.ts</c>.
/// </remarks>
internal static class OfficerChain
{
    /// <summary>Gives a new, unsaved Command its officers, or none when all of its Units are unled.</summary>
    public static async Task AppointAsync(AscendantEmpireContext context, Command command, IReadOnlyCollection<UnitToLead> units, CancellationToken cancelToken)
    {
        DomainType[] domains = [.. units.Where(unit => IsCommissioned(unit.OrganisationTag)).Select(unit => unit.MovementDomain).Distinct()];

        if (domains.Length == 0)
        {
            return;
        }

        // Only ships and submarines can share a Command, and the ships' officers lead both.
        DomainType domain = domains.Contains(DomainType.Water) ? DomainType.Water : domains[0];
        IReadOnlyList<int?> ceilings = await OfficerRankLadder.GetInUseRankCeilingsAsync(context, command.OwnerPlayerId, domain, cancelToken);

        command.Officers = Build(domain, ceilings, units);
    }

    /// <summary>The chain for these Units, commander first and every officer after their superior.</summary>
    /// <param name="ceilings">The most troops each rank in use may lead, lowest rank first.</param>
    public static List<CommandOfficer> Build(DomainType domain, IReadOnlyList<int?> ceilings, IReadOnlyCollection<UnitToLead> units)
    {
        List<CommandOfficer> officers = [];
        (UnitInstance Unit, int Troops)[] countedUnits = [.. units.Select(unit => (unit.Unit, CountTroops(unit))).Where(unit => unit.Item2 > 0)];
        int unitIndex = 0;
        int takenFromUnit = 0;

        long countedTroops = countedUnits.Sum(unit => (long)unit.Troops);
        int lowestCovering = ceilings.ToList().FindIndex(ceiling => CommandTroopLimits.IsWithinLimit(countedTroops, ceiling));

        Appoint(superior: null, rankIndex: lowestCovering < 0 ? ceilings.Count - 1 : lowestCovering, countedTroops);

        return officers;

        void Appoint(CommandOfficer? superior, int rankIndex, long troops)
        {
            var officer = new CommandOfficer { MovementDomain = domain, Level = rankIndex + 1, SuperiorOfficer = superior };
            officers.Add(officer);

            if (rankIndex == 0 || ceilings[rankIndex - 1] is not int juniorCeiling || troops <= juniorCeiling)
            {
                officer.Units = Deal(troops);

                return;
            }

            long juniorCount = (troops + juniorCeiling - 1) / juniorCeiling;

            for (int i = 0; i < juniorCount; i++)
            {
                Appoint(officer, rankIndex - 1, (troops / juniorCount) + (i < troops % juniorCount ? 1 : 0));
            }
        }

        List<CommandOfficerUnit> Deal(long troops)
        {
            List<CommandOfficerUnit> dealt = [];

            while (troops > 0)
            {
                (UnitInstance unit, int size) = countedUnits[unitIndex];
                int taken = (int)Math.Min(troops, size - takenFromUnit);
                dealt.Add(new CommandOfficerUnit { UnitInstance = unit, Troops = taken });
                troops -= taken;
                takenFromUnit += taken;

                if (takenFromUnit == size)
                {
                    unitIndex++;
                    takenFromUnit = 0;
                }
            }

            return dealt;
        }
    }

    /// <summary>Whether Units of this organisation need an officer. One with no leadership model counts as commissioned.</summary>
    public static bool IsCommissioned(Tag? organisationTag)
    {
        return organisationTag is not { LeadershipModel: LeadershipModel.Unled };
    }

    private static int CountTroops(UnitToLead unit)
    {
        return (int)CommandTroopLimits.CountTroops([(unit.OrganisationTag, unit.Unit.InitialStrength)]);
    }
}
