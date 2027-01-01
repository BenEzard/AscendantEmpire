using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.UnitDesigns;

namespace AscendantEmpire.Application.Features.Military;

/// <summary>A new Unit, with what decides who leads it.</summary>
/// <param name="MovementDomain">The domain its design moves in, which can differ from that of its organisation tag.</param>
/// <param name="SmallestFormation">The troops that are never shared between two officers.</param>
internal sealed record UnitToLead(UnitInstance Unit, Tag? OrganisationTag, DomainType MovementDomain, int SmallestFormation = 1);

/// <summary>
/// Works out the chain of officers a new Command is led by.
/// </summary>
/// <remarks>
/// The rules are in <c>docs/design/units/military-organisation.md</c>, "Officer". The client works out the same chain before a Command exists, in <c>officerChain.ts</c>.
/// </remarks>
internal static class OfficerChain
{
    /// <summary>The only rank whose officers are held to one Unit Type.</summary>
    public const int LOWEST_LEVEL = 1;

    /// <summary>Gives a new, unsaved Command its officers, or none when all of its Units are unled.</summary>
    public static async Task AppointAsync(
        AscendantEmpireContext context,
        IMediator mediator,
        Command command,
        IReadOnlyCollection<UnitToLead> units,
        CancellationToken cancelToken)
    {
        if (FindDomain(units.Select(unit => (unit.OrganisationTag, unit.MovementDomain))) is not DomainType domain)
        {
            return;
        }

        IReadOnlyList<int?> ceilings = await OfficerRankLadder.GetInUseRankCeilingsAsync(context, command.OwnerPlayerId, domain, cancelToken);

        Dictionary<int, IReadOnlyCollection<int>> formationsByTagId = await FormationSizes.ReadCommissionedAsync(
            mediator,
            command.OwnerPlayerId,
            units.Select(unit => unit.OrganisationTag),
            cancelToken);

        command.Officers = Build(domain, ceilings, [.. units.Select(unit => unit with { SmallestFormation = GetSmallestFormation(unit.OrganisationTag) })]);

        int GetSmallestFormation(Tag? tag)
        {
            return tag is not null && formationsByTagId.TryGetValue(tag.Id, out IReadOnlyCollection<int>? sizes) && sizes.Count > 0 ? sizes.Min() : 1;
        }
    }

    /// <summary>Whether the Player has the ranks to lead these designs together. Several Unit Types need an officer above the lowest rank.</summary>
    public static async Task<bool> CanLeadTogetherAsync(
        AscendantEmpireContext context,
        int playerId,
        IReadOnlyCollection<(int UnitTemplateId, Tag? OrganisationTag, DomainType MovementDomain)> designs,
        CancellationToken cancelToken)
    {
        bool hasSeveralTypes = designs.Where(design => IsCommissioned(design.OrganisationTag)).Select(design => design.UnitTemplateId).Distinct().Count() > 1;

        return hasSeveralTypes == false
            || FindDomain(designs.Select(design => (design.OrganisationTag, design.MovementDomain))) is not DomainType domain
            || (await OfficerRankLadder.GetInUseRankCeilingsAsync(context, playerId, domain, cancelToken)).Count > LOWEST_LEVEL;
    }

    /// <summary>The chain for these Units, commander first and every officer after their superior.</summary>
    /// <remarks>
    /// Where no rank in use may lead them all, which only the spawn tool allows, the most senior one does so anyway.
    /// </remarks>
    /// <param name="ceilings">The most troops each rank in use may lead, lowest rank first.</param>
    public static List<CommandOfficer> Build(DomainType domain, IReadOnlyList<int?> ceilings, IReadOnlyCollection<UnitToLead> units)
    {
        UnitToLead[] soldiers = [.. units.Where(unit => IsCommissioned(unit.OrganisationTag))];
        long countedTroops = units.Sum(CountTroops);
        List<CommandOfficer> officers = [];

        IEnumerable<List<CommandOfficerUnit>> shares = ceilings.Count == 1
            ? [[.. soldiers.Select(unit => new CommandOfficerUnit { UnitInstance = unit.Unit, Troops = unit.Unit.InitialStrength })]]
            : soldiers.GroupBy(unit => unit.Unit.UnitTemplateId).SelectMany(unitType => ShareOut([.. unitType], ceilings[0]));

        List<LedTroops> unassigned = [.. shares.Select(share => Appoint(LOWEST_LEVEL, share, []))];

        for (int rankIndex = 1; rankIndex < ceilings.Count && (unassigned.Count > 1 || CommandTroopLimits.IsWithinLimit(countedTroops, ceilings[rankIndex - 1]) == false); rankIndex++)
        {
            bool isCommander = rankIndex == ceilings.Count - 1 || CommandTroopLimits.IsWithinLimit(countedTroops, ceilings[rankIndex]);
            List<List<LedTroops>> groups = isCommander ? [unassigned] : FillUp(unassigned, ceilings[rankIndex]);

            // One left over alone reports straight to the next officer up.
            unassigned = groups.ConvertAll(group => isCommander || group.Count > 1 ? Appoint(rankIndex + 1, [], group) : group[0]);
        }

        return [.. officers.OrderByDescending(officer => officer.Level)];

        LedTroops Appoint(int level, List<CommandOfficerUnit> led, List<LedTroops> juniors)
        {
            var officer = new CommandOfficer { MovementDomain = domain, Level = level, Units = led };
            officers.Add(officer);

            foreach (LedTroops junior in juniors)
            {
                junior.Officer.SuperiorOfficer = officer;
            }

            return new LedTroops(officer, led.Sum(part => (long)part.Troops) + juniors.Sum(junior => junior.Troops));
        }
    }

    /// <summary>Whether Units of this organisation need an officer. One with no leadership model counts as commissioned.</summary>
    public static bool IsCommissioned(Tag? organisationTag)
    {
        return organisationTag is not { LeadershipModel: LeadershipModel.Unled };
    }

    /// <summary>An officer, with the troops they lead directly and through juniors.</summary>
    private sealed record LedTroops(CommandOfficer Officer, long Troops);

    /// <summary>Divides the Units of one type into shares of whole formations, each as large as the limit allows.</summary>
    private static List<List<CommandOfficerUnit>> ShareOut(IReadOnlyCollection<UnitToLead> units, int? ceiling)
    {
        int smallestFormation = units.First().SmallestFormation;
        int capacity = ceiling is int limit ? Math.Max(1, limit / smallestFormation) * smallestFormation : int.MaxValue;
        List<List<CommandOfficerUnit>> shares = [];
        int room = 0;

        foreach (UnitToLead unit in units)
        {
            for (int remaining = unit.Unit.InitialStrength; remaining > 0;)
            {
                if (room == 0)
                {
                    shares.Add([]);
                    room = capacity;
                }

                int taken = Math.Min(remaining, room);
                shares[^1].Add(new CommandOfficerUnit { UnitInstance = unit.Unit, Troops = taken });
                remaining -= taken;
                room -= taken;
            }
        }

        return shares;
    }

    /// <summary>Gathers officers in order, each group as large as the limit allows.</summary>
    private static List<List<LedTroops>> FillUp(List<LedTroops> officers, int? ceiling)
    {
        List<List<LedTroops>> groups = [];

        foreach (LedTroops officer in officers)
        {
            if (groups.Count == 0 || CommandTroopLimits.IsWithinLimit(groups[^1].Sum(member => member.Troops) + officer.Troops, ceiling) == false)
            {
                groups.Add([]);
            }

            groups[^1].Add(officer);
        }

        return groups;
    }

    /// <summary>The domain the officers come from, or null when nobody needs one.</summary>
    private static DomainType? FindDomain(IEnumerable<(Tag? OrganisationTag, DomainType MovementDomain)> designs)
    {
        DomainType[] domains = [.. designs.Where(design => IsCommissioned(design.OrganisationTag)).Select(design => design.MovementDomain).Distinct()];

        if (domains.Length == 0)
        {
            return null;
        }

        // Only ships and submarines can share a Command, and the ships' officers lead both.
        return domains.Contains(DomainType.Water) ? DomainType.Water : domains[0];
    }

    private static long CountTroops(UnitToLead unit)
    {
        return CommandTroopLimits.CountTroops([(unit.OrganisationTag, unit.Unit.InitialStrength)]);
    }
}
