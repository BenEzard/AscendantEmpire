using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.BackendContracts.Turns.GetCurrentCampaignTurn;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Maps.CampaignMaps;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Diplomacy;

/// <summary>
/// The shared-tile arrangement the encounter fixtures start from: one of the Player's Forces on a tile, and two other Players to meet there.
/// </summary>
internal abstract class EncounterTestBase : InMemoryTestBase
{
    protected const int GAME_ID = 1;
    protected const int PLAYER_ID = 10;
    protected const int ENEMY_PLAYER_ID = 11;
    protected const int SECOND_ENEMY_PLAYER_ID = 12;
    protected const int TILE_ID = 100;
    protected const int OTHER_TILE_ID = 101;
    protected const int OWN_FORCE_ID = 50;
    protected const int ENEMY_FORCE_ID = 60;
    protected const int SECOND_ENEMY_FORCE_ID = 61;
    protected const int ROUND = 4;

    protected ICampaignTurnService CampaignTurnService { get; private set; } = null!;

    [SetUp]
    public async Task SeedSharedTileAsync()
    {
        CampaignTurnService = Substitute.For<ICampaignTurnService>();
        GivenTurnOf(PLAYER_ID);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.Players.AddRange(BuildPlayer(PLAYER_ID), BuildPlayer(ENEMY_PLAYER_ID), BuildPlayer(SECOND_ENEMY_PLAYER_ID));
        context.CampaignMaps.AddRange(BuildTile(TILE_ID, x: 3), BuildTile(OTHER_TILE_ID, x: 4));

        await context.SaveChangesAsync();
        await AddForceAsync(OWN_FORCE_ID, PLAYER_ID);
    }

    protected void GivenTurnOf(int playerId)
    {
        CampaignTurnService.GetCurrentCampaignTurnAsync(GAME_ID, Arg.Any<CancellationToken>())
            .Returns(ServiceResult<CurrentCampaignTurn>.Succeed(new CurrentCampaignTurn { GameId = GAME_ID, PlayerId = playerId, PlayerTurnId = 1, CurrentRoundNumber = ROUND }));
    }

    protected async Task AddForceAsync(int unitInstanceId, int playerId, int campaignMapTileId = TILE_ID, int? buildingStructureInstanceId = null, int healthyCount = 10)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.UnitInstances.Add(TestUnits.WithCommand(new UnitInstance
        {
            Id = unitInstanceId,
            GameId = GAME_ID,
            PlayerId = playerId,
            CampaignMapTileId = campaignMapTileId,
            UnitTemplateId = 1,
            InitialStrength = 10,
            HealthyCount = healthyCount,
            BuildingStructureInstanceId = buildingStructureInstanceId
        }));

        await context.SaveChangesAsync();
    }

    protected async Task SpotAsync(int playerId, int unitInstanceId, int? answeredAtRound = null)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerSpottedForces.Add(new PlayerSpottedForce
        {
            GameId = GAME_ID,
            PlayerId = playerId,
            CommandId = TestUnits.OwnCommandIdOf(unitInstanceId),
            SpottedAtRound = 1,
            AnsweredAtRound = answeredAtRound
        });

        await context.SaveChangesAsync();
    }

    protected async Task MeetAsync(int otherPlayerId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerRelationships.Add(new PlayerRelationship { GameId = GAME_ID, PlayerId = PLAYER_ID, OtherPlayerId = otherPlayerId, FirstContactRound = 1 });

        await context.SaveChangesAsync();
    }

    protected async Task<int?> GetAnswerAsync(int unitInstanceId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.PlayerSpottedForces
            .Where(row => row.PlayerId == PLAYER_ID && row.CommandId == TestUnits.OwnCommandIdOf(unitInstanceId))
            .Select(row => row.AnsweredAtRound)
            .SingleAsync();
    }

    private static CampaignMap BuildTile(int campaignMapId, int x)
    {
        return new CampaignMap
        {
            CampaignMapId = campaignMapId,
            GameId = GAME_ID,
            XCoord = x,
            YCoord = 7,
            BiomeTypeId = BiomeType.Grassland,
            CampaignMapGeographyTypeId = CampaignMapGeographyType.Flat,
            Biome = null!,
            Geography = null!,
            Game = null!,
            FirstVisitor = null,
            LastVisitor = null,
            OwnedBy = null
        };
    }

    private static Player BuildPlayer(int id)
    {
        return new Player
        {
            Id = id,
            GameId = GAME_ID,
            RulerTitle = "King",
            RulerName = $"Ruler {id}",
            FactionName = $"Faction {id}",
            PeopleName = $"People {id}",
            Demonym = $"Person {id}",
            Language = "Language",
            RulerPortraitPath = Player.DEFAULT_RULER_PORTRAIT_PATH,
            Status = PlayerStatus.Active
        };
    }
}
