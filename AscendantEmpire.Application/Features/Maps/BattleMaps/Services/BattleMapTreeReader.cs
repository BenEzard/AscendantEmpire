using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.MapResources.Classes;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.MapGeneration.Landscape;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Maps.MapResources;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Maps.BattleMaps.Services;

/// <inheritdoc cref="IBattleMapTreeReader"/>
internal sealed class BattleMapTreeReader(ILogger<BattleMapTreeReader> logger, IMapResourceRegenerationReader regenerationReader) : IBattleMapTreeReader
{
    /// <summary>How many tiles away woods can take their timber from. No tile further off is ever near enough.</summary>
    private const int _TREE_REACH = 1;

    /// <inheritdoc />
    public async Task<ServiceResult<IReadOnlyList<bool>>> GetTreesAsync(
        AscendantEmpireContext context,
        int gameId,
        int campaignMapId,
        IReadOnlyList<BiomeType> biomes,
        IReadOnlyList<BattleMapBiomeType> battleMapBiomes,
        CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(biomes);
        ArgumentNullException.ThrowIfNull(battleMapBiomes);

        GameIndex? game = await context.GameIndex.AsNoTracking().SingleOrDefaultAsync(row => row.Id == gameId, cancelToken);

        if (game is null)
        {
            logger.LogWarning("Game Id {GameId} was not found, so the trees on Campaign Map Id {CampaignMapId} could not be worked out.", gameId, campaignMapId);

            return ServiceResult<IReadOnlyList<bool>>.NotFound($"Game {gameId} not found.");
        }

        Coord? centre = await context.CampaignMaps
            .AsNoTracking()
            .Where(tile => tile.CampaignMapId == campaignMapId && tile.GameId == gameId)
            .Select(tile => new Coord(tile.XCoord, tile.YCoord))
            .SingleOrDefaultAsync(cancelToken);

        if (centre is null)
        {
            logger.LogWarning("Campaign Map Id {CampaignMapId} was not found in Game Id {GameId}, so its trees could not be worked out.", campaignMapId, gameId);

            return ServiceResult<IReadOnlyList<bool>>.NotFound($"Campaign tile {campaignMapId} not found for game {gameId}.");
        }

        if (!biomes.Any(LandscapeTrees.CanHoldTree))
        {
            return ServiceResult<IReadOnlyList<bool>>.Succeed(new bool[biomes.Count]);
        }

        string? propertiesJson = await context.CampaignMapGalleryIndex
            .AsNoTracking()
            .Where(gallery => gallery.Id == game.CampaignMapIndexId)
            .Select(gallery => gallery.PropertiesJson)
            .SingleOrDefaultAsync(cancelToken);

        if (propertiesJson is null)
        {
            logger.LogWarning("Gallery map Id {CampaignMapIndexId} of Game Id {GameId} was not found, so its landscape seed is unknown.", game.CampaignMapIndexId, gameId);

            return ServiceResult<IReadOnlyList<bool>>.NotFound($"Gallery map {game.CampaignMapIndexId} not found for game {gameId}.");
        }

        CampaignMapGeometry geometry = new(
            CampaignMapOffsetId: game.CampaignMapOffsetId,
            Width: game.MapWidth,
            Height: game.MapHeight,
            WrapsHorizontally: game.HorizontalWrap,
            WrapsVertically: game.VerticalWrap);

        Dictionary<Coord, TreeCover> coverByCoord = await GetCoverAsync(context, gameId, centre, geometry, cancelToken);
        long seed = BattleMapSeed.Combine(propertiesJson, game.GenerationSeed);

        return ServiceResult<IReadOnlyList<bool>>.Succeed(LandscapeTrees.Place(seed, game.BattleMapSize, centre, geometry, biomes, battleMapBiomes, coverByCoord));
    }

    /// <summary>
    /// How wooded the campaign tile and each of its neighbours is, leaving out any whose biome holds no trees.
    /// </summary>
    /// <remarks>
    /// A wooded tile without timber is kept, at a coverage of 0. Left out, its ground would take the trees of the next nearest forest.
    /// </remarks>
    private async Task<Dictionary<Coord, TreeCover>> GetCoverAsync(
        AscendantEmpireContext context,
        int gameId,
        Coord centre,
        CampaignMapGeometry geometry,
        CancellationToken cancelToken)
    {
        IReadOnlyCollection<Coord> coords = CampaignNeighbourhood.GetCoordsToLoad(centre, geometry, _TREE_REACH);
        int[] columns = [.. coords.Select(coord => coord.X).Distinct()];
        int[] rows = [.. coords.Select(coord => coord.Y).Distinct()];

        var tiles = await context.CampaignMaps
            .AsNoTracking()
            .Where(tile => tile.GameId == gameId && columns.Contains(tile.XCoord) && rows.Contains(tile.YCoord))
            .Select(tile => new { tile.CampaignMapId, tile.XCoord, tile.YCoord, tile.BiomeTypeId, tile.CampaignMapGeographyTypeId })
            .ToListAsync(cancelToken);

        var woodedTiles = tiles.Where(tile => LandscapeTrees.IsWooded(tile.BiomeTypeId)).ToList();

        int? timberTypeId = await context.MapResourceTypes
            .AsNoTracking()
            .Where(type => type.Code == MapResourceTypeCodes.TIMBER)
            .Select(type => (int?)type.Id)
            .SingleOrDefaultAsync(cancelToken);

        if (timberTypeId is null)
        {
            return woodedTiles.ToDictionary(tile => new Coord(tile.XCoord, tile.YCoord), tile => new TreeCover(tile.BiomeTypeId, 0));
        }

        int[] tileIds = [.. woodedTiles.Select(tile => tile.CampaignMapId)];

        Dictionary<int, long> timberByTileId = await context.MapResourceInstances
            .AsNoTracking()
            .Where(instance => instance.GameId == gameId && instance.MapResourceTypeId == timberTypeId && tileIds.Contains(instance.CampaignMapId))
            .Join(
                context.MapResourceInstanceAmounts,
                instance => instance.Id,
                amount => amount.MapResourceInstanceId,
                (instance, amount) => new { instance.CampaignMapId, amount.Amount })
            .GroupBy(row => row.CampaignMapId)
            .Select(group => new { CampaignMapId = group.Key, Amount = group.Sum(row => row.Amount) })
            .ToDictionaryAsync(row => row.CampaignMapId, row => row.Amount, cancelToken);

        Dictionary<int, Dictionary<HabitatScope, RenewableHabitat>> habitatsByType = (await regenerationReader.GetRenewableHabitatConfigAsync(context, cancelToken))
            .Where(habitat => habitat.MapResourceTypeId == timberTypeId)
            .GroupBy(habitat => habitat.MapResourceTypeId)
            .ToDictionary(group => group.Key, group => group.ToDictionary(habitat => new HabitatScope(habitat.BiomeTypeId, habitat.CampaignMapGeographyTypeId)));

        return woodedTiles.ToDictionary(
            tile => new Coord(tile.XCoord, tile.YCoord),
            tile =>
            {
                RenewableHabitat? habitat = MapResourceRegenerationRules.FindHabitat(habitatsByType, timberTypeId.Value, tile.BiomeTypeId, tile.CampaignMapGeographyTypeId);
                long timber = timberByTileId.GetValueOrDefault(tile.CampaignMapId);

                return new TreeCover(tile.BiomeTypeId, habitat is { MaximumQuantity: > 0 } ? timber / (double)habitat.MaximumQuantity : 0);
            });
    }
}
