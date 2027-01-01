namespace AscendantEmpire.Application.Features.Military;

/// <summary>An officer of a Command that is being split.</summary>
/// <param name="SuperiorId">Null for the commander.</param>
/// <param name="MaxSoldiers">The most troops the officer may lead. Null means there is no limit.</param>
/// <param name="TroopsByUnitId">The troops led directly, by Unit, at full strength.</param>
internal sealed record DividingOfficer(int Id, int? SuperiorId, int Level, int? MaxSoldiers, IReadOnlyDictionary<int, int> TroopsByUnitId);

/// <summary>A Unit in one of the groups, or a part cut from one.</summary>
/// <param name="UnitId">The Unit as it was before the split.</param>
/// <param name="UnitTemplateId">Its Unit Type.</param>
/// <param name="CountedTroops">At full strength. Zero when its organisation does not count towards the limit.</param>
internal sealed record PieceToLead(int UnitId, int UnitTemplateId, int CountedTroops, bool IsCommissioned);

/// <summary>Who leads each group of a split, and which group each officer goes with.</summary>
/// <param name="LeaderIds">One for each group, null when it has no officer.</param>
/// <param name="GroupIndexByOfficerId">Holds every officer exactly once.</param>
/// <param name="LeaderlessGroups">The groups that need an officer and have none, in order. The split is refused unless this is empty.</param>
internal sealed record OfficerAssignment(IReadOnlyList<int?> LeaderIds, IReadOnlyDictionary<int, int> GroupIndexByOfficerId, IReadOnlyList<int> LeaderlessGroups);

/// <summary>The troops of one piece that an officer leads directly after a split.</summary>
internal sealed record PieceLed(int OfficerId, int GroupIndex, int PieceIndex, int Troops);

/// <summary>
/// Shares a Command's officers between the groups it is split into on the campaign map.
/// </summary>
/// <remarks>
/// The rules are in <c>docs/design/units/military-organisation.md</c>, "Splitting and merging". The split dialog works out the same assignment, in <c>officerDivision.ts</c>.
/// </remarks>
internal static class OfficerDivision
{
    /// <summary>
    /// Finds every group with commissioned Units an officer who can lead it, whenever that is possible.
    /// </summary>
    /// <remarks>
    /// Starting with the group the fewest officers can lead, any of them can lead all the later ones, so which of them is taken never costs a later group its officer.
    /// </remarks>
    public static OfficerAssignment Assign(IReadOnlyCollection<DividingOfficer> officers, IReadOnlyList<IReadOnlyList<PieceToLead>> groups)
    {
        Dictionary<int, DividingOfficer> officersById = officers.ToDictionary(officer => officer.Id);
        ILookup<int?, DividingOfficer> juniorsBySuperiorId = officers.ToLookup(officer => officer.SuperiorId);
        int?[] leaderIds = new int?[groups.Count];
        Dictionary<int, int> groupIndexByLeaderId = [];
        List<int> leaderlessGroups = [];

        IEnumerable<int> hardestFirst = Enumerable.Range(0, groups.Count)
            .Where(index => groups[index].Any(piece => piece.IsCommissioned))
            .OrderBy(index => officers.Count(officer => CanLead(officer, groups[index])))
            .ThenByDescending(index => CountTroops(groups[index]))
            .ThenBy(index => index);

        foreach (int index in hardestFirst)
        {
            DividingOfficer? leader = officers
                .Where(officer => groupIndexByLeaderId.ContainsKey(officer.Id) == false && CanLead(officer, groups[index]))
                .OrderByDescending(officer => officer.SuperiorId is null)
                .ThenBy(officer => officer.MaxSoldiers ?? int.MaxValue)
                .ThenByDescending(officer => CountTroopsAlreadyLed(officer, juniorsBySuperiorId, groups[index]))
                // Of those alike, the one who leaves the fewest troops behind.
                .ThenBy(officer => officer.TroopsByUnitId.Values.Sum())
                .ThenBy(officer => IsLeavingWithASuperior(officer))
                .ThenBy(officer => officer.Id)
                .FirstOrDefault();

            if (leader is null)
            {
                leaderlessGroups.Add(index);

                continue;
            }

            leaderIds[index] = leader.Id;
            groupIndexByLeaderId[leader.Id] = index;
        }

        leaderlessGroups.Sort();

        return new OfficerAssignment(leaderIds, officers.ToDictionary(officer => officer.Id, FindGroup), leaderlessGroups);

        // Everybody not leading a group stays with the nearest superior who is.
        int FindGroup(DividingOfficer officer)
        {
            for (DividingOfficer? current = officer; current is not null; current = FindSuperior(current))
            {
                if (groupIndexByLeaderId.TryGetValue(current.Id, out int index))
                {
                    return index;
                }
            }

            return 0;
        }

        bool IsLeavingWithASuperior(DividingOfficer officer)
        {
            for (DividingOfficer? superior = FindSuperior(officer); superior?.SuperiorId is not null; superior = FindSuperior(superior))
            {
                if (groupIndexByLeaderId.ContainsKey(superior.Id))
                {
                    return true;
                }
            }

            return false;
        }

        DividingOfficer? FindSuperior(DividingOfficer officer)
        {
            return officer.SuperiorId is int superiorId ? officersById[superiorId] : null;
        }
    }

    /// <summary>
    /// Shares out the soldiers of every group that has a leader: each officer keeps those of theirs that are still with them, and the leader takes the rest.
    /// </summary>
    public static List<PieceLed> DealTroops(IReadOnlyCollection<DividingOfficer> officers, IReadOnlyList<IReadOnlyList<PieceToLead>> groups, OfficerAssignment assignment)
    {
        List<PieceLed> dealt = [];

        for (int groupIndex = 0; groupIndex < groups.Count; groupIndex++)
        {
            if (assignment.LeaderIds[groupIndex] is not int leaderId)
            {
                continue;
            }

            int[] undealt = [.. groups[groupIndex].Select(piece => piece.IsCommissioned ? piece.CountedTroops : 0)];

            foreach (DividingOfficer officer in officers
                .Where(officer => assignment.GroupIndexByOfficerId[officer.Id] == groupIndex)
                .OrderByDescending(officer => officer.Id == leaderId)
                .ThenBy(officer => officer.Id))
            {
                foreach ((int unitId, int troops) in officer.TroopsByUnitId)
                {
                    Deal(officer.Id, groupIndex, undealt, troops, piece => piece.UnitId == unitId);
                }
            }

            Deal(leaderId, groupIndex, undealt, int.MaxValue, _ => true);
        }

        return
        [
            .. dealt
                .GroupBy(led => (led.OfficerId, led.GroupIndex, led.PieceIndex))
                .Select(parts => new PieceLed(parts.Key.OfficerId, parts.Key.GroupIndex, parts.Key.PieceIndex, parts.Sum(part => part.Troops)))
        ];

        void Deal(int officerId, int groupIndex, int[] undealt, int most, Func<PieceToLead, bool> isTheirs)
        {
            for (int pieceIndex = 0; pieceIndex < undealt.Length; pieceIndex++)
            {
                int taken = isTheirs(groups[groupIndex][pieceIndex]) ? Math.Min(undealt[pieceIndex], most) : 0;

                if (taken > 0)
                {
                    dealt.Add(new PieceLed(officerId, groupIndex, pieceIndex, taken));
                    undealt[pieceIndex] -= taken;

                    // The leader takes whatever is left, however much that is.
                    most -= most == int.MaxValue ? 0 : taken;
                }
            }
        }
    }

    /// <summary>Whether the officer's limit covers the group. One of the lowest rank can also lead only one Unit Type.</summary>
    private static bool CanLead(DividingOfficer officer, IReadOnlyList<PieceToLead> group)
    {
        return CommandTroopLimits.IsWithinLimit(CountTroops(group), officer.MaxSoldiers)
            && (officer.Level > OfficerChain.LOWEST_LEVEL || group.Where(piece => piece.IsCommissioned).Select(piece => piece.UnitTemplateId).Distinct().Count() <= 1);
    }

    private static long CountTroops(IReadOnlyList<PieceToLead> group)
    {
        return group.Sum(piece => (long)piece.CountedTroops);
    }

    /// <summary>How many of the group's troops the officer leads now, directly or through juniors.</summary>
    private static int CountTroopsAlreadyLed(DividingOfficer officer, ILookup<int?, DividingOfficer> juniorsBySuperiorId, IReadOnlyList<PieceToLead> group)
    {
        return officer.TroopsByUnitId.Sum(led => Math.Min(led.Value, group.Where(piece => piece.UnitId == led.Key).Sum(piece => piece.CountedTroops)))
            + juniorsBySuperiorId[officer.Id].Sum(junior => CountTroopsAlreadyLed(junior, juniorsBySuperiorId, group));
    }
}
