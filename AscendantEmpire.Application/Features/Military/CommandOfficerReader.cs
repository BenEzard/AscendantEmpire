using AscendantEmpire.Application.Data;
using AscendantEmpire.BackendContracts.ForceOrders.SplitForce;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Military;

/// <summary>
/// Reads the officers of a player's Commands, with the title and limit of the rank each one holds.
/// </summary>
internal static class CommandOfficerReader
{
    /// <remarks>An officer keeps a rank the player has stopped using, so every rank is read and not only those in use.</remarks>
    public static async Task<List<SplitOfficer>> ReadAsync(AscendantEmpireContext context, int playerId, IReadOnlyCollection<int> commandIds, CancellationToken cancelToken)
    {
        var officers = await context.CommandOfficers
            .AsNoTracking()
            .Where(officer => commandIds.Contains(officer.CommandId))
            .OrderBy(officer => officer.Id)
            .Select(officer => new
            {
                officer.Id,
                officer.CommandId,
                officer.SuperiorOfficerId,
                officer.MovementDomain,
                officer.Level,
                Units = officer.Units.Select(led => new SplitOfficerUnit { UnitInstanceId = led.UnitInstanceId, Troops = led.Troops }).ToList()
            })
            .ToListAsync(cancelToken);

        if (officers.Count == 0)
        {
            return [];
        }

        Dictionary<(DomainType Domain, int Level), (string Title, int? MaxSoldiers)> ranks = await context.PlayerOfficerRanks
            .AsNoTracking()
            .Where(rank => rank.PlayerId == playerId)
            .ToDictionaryAsync(rank => (rank.MovementDomain, rank.Level), rank => (rank.Title, rank.MaxSoldiers), cancelToken);

        return officers.ConvertAll(officer =>
        {
            // A domain with no ranks saved uses the defaults, as OfficerRankLadder does.
            if (ranks.TryGetValue((officer.MovementDomain, officer.Level), out (string Title, int? MaxSoldiers) rank) == false)
            {
                MilitaryOrganisationDefaults.RankDefault rankDefault = MilitaryOrganisationDefaults.RanksForDomain(officer.MovementDomain)[officer.Level - 1];
                rank = (rankDefault.Title, rankDefault.MaxSoldiers);
            }

            return new SplitOfficer
            {
                Id = officer.Id,
                CommandId = officer.CommandId,
                SuperiorOfficerId = officer.SuperiorOfficerId,
                MovementDomain = officer.MovementDomain,
                Level = officer.Level,
                Title = rank.Title,
                MaxSoldiers = rank.MaxSoldiers,
                Units = officer.Units
            };
        });
    }
}
