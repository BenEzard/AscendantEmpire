using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Domain.Entities.Games;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Diplomacy.Services;

/// <inheritdoc cref="IEncounterAnswerWriter" />
internal class EncounterAnswerWriter : IEncounterAnswerWriter
{
    /// <inheritdoc />
    public async Task<int> AnswerAsync(AscendantEmpireContext context, int gameId, int playerId, int campaignMapTileId, int roundNumber, CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        var enemies = await context.UnitInstances
            .AsNoTracking()
            .Where(unit => unit.GameId == gameId && unit.CampaignMapTileId == campaignMapTileId && unit.PlayerId != playerId && unit.HealthyCount + unit.InjuredCount > 0)
            .Select(unit => new { unit.Id, unit.CommandId })
            .ToListAsync(cancelToken);

        HashSet<ForceKey> enemyForces = [.. enemies.Select(enemy => ForceKey.Of(enemy.Id, enemy.CommandId))];

        if (enemyForces.Count == 0)
        {
            return 0;
        }

        // Tracked, because the answer is written onto them.
        List<PlayerSpottedForce> spottedForces = await context.PlayerSpottedForces
            .Where(row => row.GameId == gameId && row.PlayerId == playerId)
            .ToListAsync(cancelToken);

        List<PlayerSpottedForce> spottedHere = spottedForces.FindAll(row => enemyForces.Contains(SpottedForceReader.KeyOf(row)));

        foreach (PlayerSpottedForce spottedForce in spottedHere)
        {
            spottedForce.AnsweredAtRound = roundNumber;
        }

        return spottedHere.Count;
    }
}
