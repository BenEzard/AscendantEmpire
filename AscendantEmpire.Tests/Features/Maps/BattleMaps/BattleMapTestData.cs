using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Maps.BattleMaps;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Tests.Features.Maps.BattleMaps;

/// <summary>
/// Rows for in-memory tests that read a saved battle map, whose ground they choose rather than generate.
/// </summary>
internal static class BattleMapTestData
{
    public static GameIndex NewGame(int gameId, int battleMapSize)
    {
        return new GameIndex
        {
            Id = gameId,
            CampaignMapIndexId = 1,
            GameName = $"Battle Map Game {gameId}",
            NumberOfPlayers = 2,
            CreationStatus = GameCreationStatus.SetupComplete,
            PlayStatus = GamePlayStatus.InProgress,
            CreatedAt = DateTimeOffset.UtcNow,
            GenerationSeed = 7,
            BattleMapSize = battleMapSize,
            MapWidth = 3,
            MapHeight = 3
        };
    }

    public static CampaignMap NewCampaignTile(int gameId, int campaignMapId, int x, int y)
    {
        return new CampaignMap
        {
            CampaignMapId = campaignMapId,
            GameId = gameId,
            XCoord = x,
            YCoord = y,
            BiomeTypeId = BiomeType.Grassland,
            CampaignMapGeographyTypeId = CampaignMapGeographyType.Flat,
            SouthRiver = RiverWidth.None,
            EastRiver = RiverWidth.None,
            Biome = null!,
            Geography = null!,
            Game = null!,
            FirstVisitor = null,
            LastVisitor = null,
            OwnedBy = null
        };
    }

    public static BattleMapIndex NewIndex(int id, int campaignMapId, int firstBattleTileId, MapCreationStatus status = MapCreationStatus.Complete)
    {
        return new BattleMapIndex { Id = id, CampaignMapId = campaignMapId, BattleMapOffsetId = firstBattleTileId, GenerationStatus = status };
    }

    /// <summary>
    /// A square of one biome in row order, grassland unless <paramref name="biome"/> says otherwise, and level unless <paramref name="altitudeAt"/> does.
    /// </summary>
    public static IEnumerable<BattleMap> NewBattleTiles(int battleMapIndexId, int firstBattleTileId, int size, Func<int, int>? altitudeAt = null, BiomeType biome = BiomeType.Grassland)
    {
        return Enumerable.Range(0, size * size).Select(position => new BattleMap
        {
            Id = firstBattleTileId + position,
            BattleMapIndexId = battleMapIndexId,
            XCoord = position % size,
            YCoord = position / size,
            BiomeTypeId = biome,
            BattleMapBiomeTypeId = (BattleMapBiomeType)(int)biome,
            AltitudeLevel = altitudeAt?.Invoke(position) ?? 0
        });
    }
}
