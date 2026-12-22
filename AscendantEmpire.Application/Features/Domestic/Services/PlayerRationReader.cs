using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Domestic.Classes;
using AscendantEmpire.Domain.Enums.Assets;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Domestic.Services;

/// <inheritdoc cref="IPlayerRationReader" />
internal sealed class PlayerRationReader : IPlayerRationReader
{
    public async Task<IReadOnlyDictionary<int, PlayerRations>> GetRationsAsync(AscendantEmpireContext context, IReadOnlyCollection<int> playerIds, CancellationToken cancelToken = default)
    {
        if (playerIds.Count == 0)
        {
            return new Dictionary<int, PlayerRations>();
        }

        Dictionary<int, Ration> forceRationByPlayerId = await context.PlayerEdicts
            .AsNoTracking()
            .Where(edicts => playerIds.Contains(edicts.PlayerId))
            .ToDictionaryAsync(edicts => edicts.PlayerId, edicts => edicts.ForceRation, cancelToken);

        var populationRations = await context.PlayerPopulationRations
            .AsNoTracking()
            .Where(row => playerIds.Contains(row.PlayerId))
            .Select(row => new { row.PlayerId, row.AssetId, row.NationalityPlayerId, row.Ration })
            .ToListAsync(cancelToken);

        ILookup<int, (int AssetId, int NationalityPlayerId, Ration Ration)> populationByPlayerId = populationRations
            .ToLookup(row => row.PlayerId, row => (row.AssetId, row.NationalityPlayerId, row.Ration));

        return playerIds.Distinct().ToDictionary(
            playerId => playerId,
            playerId => new PlayerRations(
                playerId,
                forceRationByPlayerId.GetValueOrDefault(playerId, Ration.Full),
                populationByPlayerId[playerId].ToDictionary(row => (row.AssetId, row.NationalityPlayerId), row => row.Ration)));
    }
}
