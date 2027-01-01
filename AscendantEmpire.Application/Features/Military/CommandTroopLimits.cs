using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.Military;

/// <summary>
/// How many troops a Command can hold, and the sizes its commissioned Units can be recruited at.
/// </summary>
/// <remarks>
/// <para>The rules are in <c>docs/design/units/military-organisation.md</c>, "A Command's troop limit". A null limit means there is none.</para>
/// <para>An unled Unit's sizes are checked by <see cref="Units.Classes.UnledSpawnRules"/>.</para>
/// </remarks>
internal static class CommandTroopLimits
{
    /// <summary>Reads the Player's limit for a Command.</summary>
    /// <param name="movementDomains">The domains the Command's designs move in, which can differ from those of their organisation tags.</param>
    public static async Task<int?> ReadLimitAsync(AscendantEmpireContext context, int playerId, IEnumerable<DomainType> movementDomains, CancellationToken cancelToken)
    {
        List<IReadOnlyList<int?>> ceilingsByDomain = [];

        foreach (DomainType domain in movementDomains.Distinct())
        {
            ceilingsByDomain.Add(await OfficerRankLadder.GetInUseRankCeilingsAsync(context, playerId, domain, cancelToken));
        }

        return GetLimit(ceilingsByDomain);
    }

    /// <summary>The most troops the highest rank may lead, or the lowest such limit when there are several domains.</summary>
    /// <param name="ceilingsByDomain">For each domain, what each rank in use may lead, lowest rank first.</param>
    public static int? GetLimit(IEnumerable<IReadOnlyList<int?>> ceilingsByDomain)
    {
        // Min skips nulls, so a domain with no limit gives way to one that has one.
        return ceilingsByDomain.Min(ceilings => ceilings[^1]);
    }

    /// <summary>The troops that use up the limit: every Unit's, except where its organisation is exempt.</summary>
    /// <remarks>The client counts them the same way to find the commander's rank, in <c>hierarchyTree.ts</c>.</remarks>
    /// <param name="units">Each Unit's organisation and its troops at full strength.</param>
    public static long CountTroops(IEnumerable<(Tag? OrganisationTag, int Troops)> units)
    {
        return units.Where(unit => unit.OrganisationTag is not { CountsTowardsCommandLimit: false }).Sum(unit => (long)unit.Troops);
    }

    /// <param name="countedTroops">The whole Command's, from <see cref="CountTroops"/>.</param>
    public static bool IsWithinLimit(long countedTroops, int? limit)
    {
        return limit is null || countedTroops <= limit;
    }

    /// <summary>Whether a commissioned Unit can be this size: a whole number of its smallest formation, up to the limit.</summary>
    /// <param name="smallestFormation">The first of <see cref="FormationSizes.For"/>. When that is empty, no size is allowed.</param>
    public static bool IsCommissionedSizeAllowed(int troops, int smallestFormation, int? limit)
    {
        return troops > 0 && troops % smallestFormation == 0 && IsWithinLimit(troops, limit);
    }
}
