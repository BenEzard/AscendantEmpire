using AscendantEmpire.Application.Features.Military;

namespace AscendantEmpire.Tests.Features.Military;

/// <summary>
/// Unit tests for <see cref="OfficerDivision"/>, over random Commands and divisions. Each seed is one Command, so a failure can be repeated.
/// </summary>
internal class OfficerDivisionTests
{
    private const int _SEEDS = 300;

    [Test, Description("A split is refused exactly when no way of handing out the officers covers every group that needs one, found here by trying them all.")]
    public void ShouldFindEveryGroupAnOfficerWheneverThatIsPossible([Range(1, 5)] int groupCount)
    {
        for (int seed = 0; seed < _SEEDS; seed++)
        {
            (List<DividingOfficer> officers, List<List<PieceToLead>> groups) = BuildDivision(seed, groupCount);

            OfficerAssignment assignment = OfficerDivision.Assign(officers, groups);

            Assert.That(assignment.LeaderlessGroups.Count == 0, Is.EqualTo(CanEveryGroupBeLed(officers, groups, groupIndex: 0, used: [])), $"Seed {seed}");
        }
    }

    [Test, Description("No officer is created, lost or given more than their rank can lead, everybody else follows a superior, and every soldier has one direct leader.")]
    public void ShouldKeepEveryOfficerAndLeadEveryTroop([Range(1, 5)] int groupCount)
    {
        for (int seed = 0; seed < _SEEDS; seed++)
        {
            (List<DividingOfficer> officers, List<List<PieceToLead>> groups) = BuildDivision(seed, groupCount);
            OfficerAssignment assignment = OfficerDivision.Assign(officers, groups);

            if (assignment.LeaderlessGroups.Count > 0)
            {
                continue;
            }

            List<PieceLed> dealt = OfficerDivision.DealTroops(officers, groups, assignment);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(assignment.GroupIndexByOfficerId.Keys, Is.EquivalentTo(officers.Select(officer => officer.Id)), $"Seed {seed}");

                foreach (DividingOfficer officer in officers)
                {
                    int groupIndex = assignment.GroupIndexByOfficerId[officer.Id];

                    if (assignment.LeaderIds[groupIndex] == officer.Id)
                    {
                        Assert.That(CanLead(officer, groups[groupIndex]), Is.True, $"Seed {seed}");
                    }
                    else
                    {
                        Assert.That(groupIndex, Is.EqualTo(assignment.GroupIndexByOfficerId[officer.SuperiorId!.Value]), $"Seed {seed}");
                    }
                }

                for (int groupIndex = 0; groupIndex < groups.Count; groupIndex++)
                {
                    int[] led = [.. groups[groupIndex].Select((_, pieceIndex) => dealt.Where(part => part.GroupIndex == groupIndex && part.PieceIndex == pieceIndex).Sum(part => part.Troops))];
                    bool hasLeader = assignment.LeaderIds[groupIndex] is not null;

                    Assert.That(led, Is.EqualTo(groups[groupIndex].Select(piece => hasLeader && piece.IsCommissioned ? piece.CountedTroops : 0)), $"Seed {seed}");
                }

                Assert.That(dealt.Select(part => assignment.GroupIndexByOfficerId[part.OfficerId]), Is.EqualTo(dealt.Select(part => part.GroupIndex)), $"Seed {seed}");
            }
        }
    }

    [Test, Description("Officers will gain experience on their own, so of those who could lead a group it is the one already leading those troops who leaves with them.")]
    public void ShouldSendTroopsWithTheOfficerAlreadyLeadingThem([Range(0, 3)] int leavingUnit)
    {
        List<DividingOfficer> officers =
        [
            new(Id: 1, SuperiorId: null, Level: 2, MaxSoldiers: 220, new Dictionary<int, int>()),
            .. Enumerable.Range(0, 4).Select(unit => new DividingOfficer(Id: unit + 2, SuperiorId: 1, Level: 1, MaxSoldiers: 44, new Dictionary<int, int> { [unit] = 40 }))
        ];
        ILookup<bool, PieceToLead> pieces = Enumerable.Range(0, 4).Select(unit => new PieceToLead(unit, unit, 40, IsCommissioned: true)).ToLookup(piece => piece.UnitId == leavingUnit);

        OfficerAssignment assignment = OfficerDivision.Assign(officers, [[.. pieces[false]], [.. pieces[true]]]);

        Assert.That(assignment.LeaderIds, Is.EqualTo(new int?[] { 1, leavingUnit + 2 }));
    }

    [Test, Description("When one Unit is shared between officers, the one whose share is nearest what leaves goes with it, so the fewest soldiers are left without their own officer.")]
    public void ShouldLeaveTheFewestTroopsBehind([Values(10, 20, 30, 40)] int leavingTroops)
    {
        int[] shares = [40, 30, 20, 10];
        List<DividingOfficer> officers =
        [
            new(Id: 1, SuperiorId: null, Level: 2, MaxSoldiers: 220, new Dictionary<int, int>()),
            .. shares.Select((share, index) => new DividingOfficer(Id: index + 2, SuperiorId: 1, Level: 1, MaxSoldiers: 44, new Dictionary<int, int> { [0] = share }))
        ];

        OfficerAssignment assignment = OfficerDivision.Assign(officers, [[new PieceToLead(0, 0, shares.Sum() - leavingTroops, true)], [new PieceToLead(0, 0, leavingTroops, true)]]);

        Assert.That(assignment.LeaderIds[1], Is.EqualTo(Array.IndexOf(shares, leavingTroops) + 2));
    }

    private static bool CanLead(DividingOfficer officer, List<PieceToLead> group)
    {
        return CommandTroopLimits.IsWithinLimit(group.Sum(piece => piece.CountedTroops), officer.MaxSoldiers)
            && (officer.Level > 1 || group.Where(piece => piece.IsCommissioned).Select(piece => piece.UnitTemplateId).Distinct().Count() == 1);
    }

    private static bool CanEveryGroupBeLed(List<DividingOfficer> officers, List<List<PieceToLead>> groups, int groupIndex, HashSet<int> used)
    {
        if (groupIndex == groups.Count)
        {
            return true;
        }

        if (groups[groupIndex].Exists(piece => piece.IsCommissioned) == false)
        {
            return CanEveryGroupBeLed(officers, groups, groupIndex + 1, used);
        }

        return officers.Exists(officer => used.Contains(officer.Id) == false
            && CanLead(officer, groups[groupIndex])
            && CanEveryGroupBeLed(officers, groups, groupIndex + 1, [.. used, officer.Id]));
    }

    /// <summary>A Command of two Unit Types, scouts and uncounted settlers under a random chain of officers, divided at random into groups.</summary>
    private static (List<DividingOfficer> Officers, List<List<PieceToLead>> Groups) BuildDivision(int seed, int groupCount)
    {
        var random = new Random(seed);
        int?[] limitByLevel = [20, 60, null];
        int[] unitSizes = [.. Enumerable.Range(0, random.Next(1, 4)).Select(_ => random.Next(1, 8) * 10)];
        List<DividingOfficer> officers = [new(Id: 1, SuperiorId: null, Level: 3, MaxSoldiers: null, new Dictionary<int, int>())];
        List<int> levels = [2];

        int attempts = random.Next(6);

        for (int attempt = 0; attempt < attempts; attempt++)
        {
            int superior = random.Next(officers.Count);

            if (levels[superior] > 0)
            {
                int level = random.Next(levels[superior]);
                int unit = random.Next(unitSizes.Length);
                officers.Add(new DividingOfficer(officers.Count + 1, officers[superior].Id, level + 1, limitByLevel[level], new Dictionary<int, int> { [unit] = random.Next(1, unitSizes[unit] + 1) }));
                levels.Add(level);
            }
        }

        List<List<PieceToLead>> groups = [.. Enumerable.Range(0, groupCount).Select(_ => new List<PieceToLead>())];

        for (int unit = 0; unit < unitSizes.Length; unit++)
        {
            foreach (IGrouping<int, int> piece in Enumerable.Range(0, unitSizes[unit] / 10).GroupBy(_ => random.Next(groupCount)))
            {
                groups[piece.Key].Add(new PieceToLead(unit, UnitTemplateId: unit % 2, piece.Count() * 10, IsCommissioned: true));
            }
        }

        groups[random.Next(groupCount)].Add(new PieceToLead(unitSizes.Length, UnitTemplateId: 2, CountedTroops: 0, IsCommissioned: false));
        groups[random.Next(groupCount)].Add(new PieceToLead(unitSizes.Length + 1, UnitTemplateId: 3, CountedTroops: 10, IsCommissioned: false));

        return (officers, groups);
    }
}
