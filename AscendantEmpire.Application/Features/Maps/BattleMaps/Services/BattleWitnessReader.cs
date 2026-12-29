using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Options;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AscendantEmpire.Application.Features.Maps.BattleMaps.Services;

/// <inheritdoc cref="IBattleWitnessReader"/>
internal sealed class BattleWitnessReader(ICoalitionResolver coalitionResolver, IOptions<GameSettings> gameSettings) : IBattleWitnessReader
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<BattleStepWitness>> GetWitnessesAsync(
        AscendantEmpireContext context,
        int gameId,
        int battleId,
        int actingPlayerId,
        BattleMapTerrain terrain,
        int fromTileId,
        int toTileId,
        CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(terrain);

        IReadOnlyCollection<VisionCoalition> coalitions = await coalitionResolver.ResolveAsync(context, gameId, cancelToken);
        List<VisionCoalition> observingCoalitions = [.. coalitions.Where(coalition => !coalition.MemberPlayerIds.Contains(actingPlayerId))];
        int[] observingPlayerIds = [.. observingCoalitions.SelectMany(coalition => coalition.MemberPlayerIds)];

        // Distinct, because Units that share a tile and a Sight see the same things.
        var observers = await context.BattleUnits
            .Where(unit => unit.BattleId == battleId && observingPlayerIds.Contains(unit.UnitInstance.PlayerId))
            .Where(unit => unit.BattleMapTileId != null && unit.HealthyCount + unit.InjuredCount > 0)
            .Select(unit => new { unit.UnitInstance.PlayerId, TileId = unit.BattleMapTileId!.Value, SightRaw = unit.UnitInstance.UnitTemplate.Compiled!.TotalSight })
            .Distinct()
            .ToListAsync(cancelToken);

        Dictionary<int, int> positionsByTileId = terrain.Tiles.Select((tile, position) => (tile.Id, position)).ToDictionary(tile => tile.Id, tile => tile.position);
        int fromPosition = positionsByTileId[fromTileId];
        int toPosition = positionsByTileId[toTileId];
        int multiplier = gameSettings.Value.BattleMapSettings.BattlefieldSightMultiplier;

        ILookup<int, IReadOnlyList<int>> watchedByPlayerId = observers
            .Where(observer => positionsByTileId.ContainsKey(observer.TileId))
            .ToLookup(observer => observer.PlayerId, observer => GetWatched(terrain.Grid, positionsByTileId[observer.TileId], observer.SightRaw, multiplier));

        List<BattleStepWitness> witnesses = [];

        foreach (VisionCoalition coalition in observingCoalitions)
        {
            List<IReadOnlyList<int>> watched = [.. coalition.MemberPlayerIds.SelectMany(playerId => watchedByPlayerId[playerId])];
            bool sawFrom = watched.Exists(positions => positions.Contains(fromPosition));
            bool sawTo = watched.Exists(positions => positions.Contains(toPosition));

            if (sawFrom || sawTo)
            {
                witnesses.AddRange(coalition.MemberPlayerIds.Select(playerId => new BattleStepWitness(playerId, sawFrom, sawTo)));
            }
        }

        return [.. witnesses.OrderBy(witness => witness.PlayerId)];
    }

    private static IReadOnlyList<int> GetWatched(BattleSightGrid grid, int position, long sightRaw, int multiplier)
    {
        return BattleFieldOfView.GetSight(grid, position, BattleFieldOfView.GetRange(sightRaw, multiplier, grid.Altitudes[position])).Watched;
    }
}
