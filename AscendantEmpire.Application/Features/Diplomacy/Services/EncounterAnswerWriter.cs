using AscendantEmpire.Application.Data;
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

        List<int> enemyCommandIds = await context.UnitInstances
            .Where(unit => unit.GameId == gameId && unit.CampaignMapTileId == campaignMapTileId && unit.PlayerId != playerId && unit.HealthyCount + unit.InjuredCount > 0)
            .Select(unit => unit.CommandId)
            .Distinct()
            .ToListAsync(cancelToken);

        if (enemyCommandIds.Count == 0)
        {
            return 0;
        }

        // Tracked, because the answer is written onto them.
        List<PlayerSpottedForce> spottedHere = await context.PlayerSpottedForces
            .Where(row => row.GameId == gameId && row.PlayerId == playerId && enemyCommandIds.Contains(row.CommandId))
            .ToListAsync(cancelToken);

        foreach (PlayerSpottedForce spottedForce in spottedHere)
        {
            spottedForce.AnsweredAtRound = roundNumber;
        }

        return spottedHere.Count;
    }
}
