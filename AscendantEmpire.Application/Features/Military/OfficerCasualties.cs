using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.UnitDesigns;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Military;

/// <summary>
/// Removes the officers who die with the last of the soldiers they lead.
/// </summary>
internal static class OfficerCasualties
{
    /// <summary>
    /// Stages the deletion of every officer left with no commissioned Unit once this one is gone. Call it before the Unit is removed from the context.
    /// </summary>
    /// <remarks>
    /// An officer who leads through juniors lasts as long as any of them has soldiers. Losses inside a Unit are not any one officer's, so an officer lasts until the whole Unit is gone.
    /// </remarks>
    public static async Task RemoveWithUnitAsync(AscendantEmpireContext context, UnitInstance lostUnit, CancellationToken cancelToken)
    {
        List<CommandOfficer> officers = await context.CommandOfficers
            .Include(officer => officer.Units)
            .Where(officer => officer.CommandId == lostUnit.CommandId)
            .ToListAsync(cancelToken);

        officers.RemoveAll(officer => context.Entry(officer).State == EntityState.Deleted);

        if (officers.Count == 0)
        {
            return;
        }

        List<int> commissionedUnitIds = await context.UnitInstances
            .Where(unit => unit.CommandId == lostUnit.CommandId && unit.Id != lostUnit.Id)
            .Where(unit => unit.UnitTemplate.Compiled!.OrganisationTag!.LeadershipModel != LeadershipModel.Unled)
            .Select(unit => unit.Id)
            .ToListAsync(cancelToken);

        // Several Units can be lost before one save, and the database still returns the earlier ones.
        HashSet<int> survivingUnitIds = [.. commissionedUnitIds.Except(context.ChangeTracker
            .Entries<UnitInstance>()
            .Where(entry => entry.State == EntityState.Deleted)
            .Select(entry => entry.Entity.Id))];

        ILookup<int?, CommandOfficer> juniorsBySuperiorId = officers.ToLookup(officer => officer.SuperiorOfficerId);

        foreach (CommandOfficer commander in juniorsBySuperiorId[null])
        {
            RemoveIfLost(commander);
        }

        void RemoveIfLost(CommandOfficer officer)
        {
            List<CommandOfficer> chain = [.. GetChain(officer)];

            if (chain.Exists(member => member.Units.Any(led => survivingUnitIds.Contains(led.UnitInstanceId))))
            {
                foreach (CommandOfficer junior in juniorsBySuperiorId[officer.Id])
                {
                    RemoveIfLost(junior);
                }
            }
            else if (survivingUnitIds.Count == 0 || chain.Exists(member => member.Units.Any(led => led.UnitInstanceId == lostUnit.Id)))
            {
                // One with no troops of their own to lose is a spare, and lives while the Command has soldiers.
                context.CommandOfficers.RemoveRange(chain);
            }
        }

        IEnumerable<CommandOfficer> GetChain(CommandOfficer officer)
        {
            return juniorsBySuperiorId[officer.Id].SelectMany(GetChain).Prepend(officer);
        }
    }
}
