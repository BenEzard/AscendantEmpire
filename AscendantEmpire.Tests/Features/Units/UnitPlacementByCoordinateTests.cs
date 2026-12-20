using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.Game.Handlers;
using AscendantEmpire.Application.Features.Game.Services;
using AscendantEmpire.Application.Features.Players.Handlers;
using AscendantEmpire.Application.Features.ForceOrders.Handlers;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Features.Units.Handlers;
using AscendantEmpire.Application.Features.Units.Services;
using AscendantEmpire.BackendContracts.ForceOrders.MoveForces;
using AscendantEmpire.BackendContracts.Turns.GetCurrentCampaignTurn;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Units;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

namespace AscendantEmpire.Tests.Features.Units;

/// <summary>
/// Tests that the handlers which place a Unit by coordinate resolve that coordinate to the right
/// campaign map tile.
/// </summary>
/// <remarks>
/// <para>
/// Both handlers used to calculate the tile id from the coordinates, and each got it wrong in its own
/// way: the spawn endpoint assumed every map starts at tile id 1, and the move handler used the
/// player's own map offset, which addresses the per-player map rather than the world map a Unit is
/// stored against. Both now resolve the coordinate to a real <see cref="CampaignMap"/> row.
/// </para>
/// <para>
/// Every test sets a throwaway game up first, so the game under test is numbered from an offset well
/// past 1 and a handler that fell back to calculating the id could not pass by coincidence.
/// </para>
/// <para>
/// Runs at the SqlServer tier. The in-memory provider was tried first and cannot serve these paths:
/// game setup writes both maps with raw SQL, and loading a <c>CompiledUnitTemplate</c> throws on its
/// owned damage profiles ("the given key Attack#DamageProfile.Burn was not present").
/// </para>
/// </remarks>
[TestFixture]
internal class UnitPlacementByCoordinateTests : GameSqlServerTestBase
{
    private const int _MAP_WIDTH = 5;
    private const int _MAP_HEIGHT = 4;

    /// <summary>The seeded settler tag is unled with a base size of 25, so a spawn must be a multiple of it.</summary>
    private const int _SETTLER_SPAWN_SIZE = 50;

    private IMediator _mediator = null!;
    private ICampaignTurnService _campaignTurnService = null!;

    [SetUp]
    public void SetUpMediator()
    {
        _campaignTurnService = Substitute.For<ICampaignTurnService>();

        // The spawn handler places its Unit through the lifecycle writer. The substituted turn service reports no open Turn, so the writer records nothing and never allocates a sequence.
        // GetGameContextHandler delegates its query to IGameContextService, which AddMediator does not register, so that goes in by hand. So do the two the
        // Force writer needs to dispose of a destroyed Force's cargo.
        ServiceProvider provider = new ServiceCollection()
            .AddSingleton(DbFactory)
            .AddScoped(_ => DbFactory.CreateDbContext())
            .AddScoped<IGameContextService, GameContextService>()
            .AddSingleton(_campaignTurnService)
            .AddScoped<IOwnCampaignTurnService, OwnCampaignTurnService>()
            .AddScoped<IPlayerTurnService, PlayerTurnService>()
            .AddScoped<IAssetNetworkConnectivityService, AssetNetworkConnectivityService>()
            .AddScoped<IAssetBankProvisioningService, AssetBankProvisioningService>()
            .AddScoped<IForceLifecycleWriter, ForceLifecycleWriter>()
            .AddMediator(typeof(GetPlayersHandler).Assembly)
            .AddLogging()
            .BuildServiceProvider();

        _mediator = provider.GetRequiredService<IMediator>();
    }

    private async Task<int> SetupGameAsync(string gameName)
    {
        ServiceResultBase.ServiceResult<int> result = await _service.SetupGameAsync(
            new SetupGameRequest(GalleryMapId: _galleryIndexId, GameName: gameName, NumberOfPlayers: 2, BattleMapSize: 50, GenerationSeed: null),
            CancellationToken.None);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        // Setup leaves the Game waiting for its slots to be claimed. These tests are about what happens *during* a Game, and the queries
        // they exercise only look at Games in progress, so start it rather than claiming seats that are beside the point here.
        await StartGameAsync(result.SuccessValue);

        return result.SuccessValue;
    }

    /// <summary>
    /// Seeds two games and returns the id of the second, whose map is numbered from an offset past 1.
    /// </summary>
    private async Task<int> SetupSecondGameAsync()
    {
        await SeedGameAsync(mapWidth: _MAP_WIDTH, mapHeight: _MAP_HEIGHT, numberOfPlayers: 2);

        await SetupGameAsync("Throwaway First Game");

        return await SetupGameAsync("Game Under Test");
    }

    private static async Task<Player> FirstPlayerAsync(AscendantEmpireContext context, int gameId)
    {
        return await context.Players.Where(p => p.GameId == gameId).OrderBy(p => p.Id).FirstAsync();
    }

    [Test, Description("A spawned Unit is placed on the game's own map row for the requested coordinate, not on an id derived by assuming the map starts at 1.")]
    public async Task SpawnPlacesUnitOnTheTileForTheRequestedCoordinateAsync()
    {
        const int xCoord = 3;
        const int yCoord = 2;

        int gameId = await SetupSecondGameAsync();

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        GameIndex game = await context.GameIndex.SingleAsync(g => g.Id == gameId);
        Player player = await FirstPlayerAsync(context, gameId);
        int settlerTemplateId = (await context.UnitTemplates.SingleAsync(t => t.Code == "SETTLER")).Id;

        int[] unitIdsBefore = await context.UnitInstances.Where(t => t.GameId == gameId).Select(t => t.Id).ToArrayAsync();

        ServiceResultBase result = await _mediator.Send(new SpawnUnitRequest(
            GameId: gameId,
            PlayerId: player.Id,
            XCoord: xCoord,
            YCoord: yCoord,
            UnitTemplateId: settlerTemplateId,
            InitialStrength: _SETTLER_SPAWN_SIZE,
            HealthyCount: _SETTLER_SPAWN_SIZE,
            InjuredCount: 0));

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        UnitInstance spawned = await verify.UnitInstances
            .Where(t => t.GameId == gameId && unitIdsBefore.Contains(t.Id) == false)
            .SingleAsync();

        CampaignMap tile = await verify.CampaignMaps.SingleAsync(cm => cm.CampaignMapId == spawned.CampaignMapTileId);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(game.CampaignMapOffsetId, Is.GreaterThan(1), "The game under test must not be the one whose map starts at id 1.");

            Assert.That(tile.XCoord, Is.EqualTo(xCoord), "The tile the Unit landed on carries the requested coordinate.");
            Assert.That(tile.YCoord, Is.EqualTo(yCoord));
            Assert.That(tile.GameId, Is.EqualTo(gameId), "The Unit is on a tile belonging to its own game.");

            // Same thing stated as the addressing rule the rest of the map code relies on.
            Assert.That(spawned.CampaignMapTileId, Is.EqualTo(game.CampaignMapOffsetId + xCoord + (yCoord * game.MapWidth)));
        }
    }

    [Test, Description("Spawning onto a coordinate past the edge of the map is refused, rather than silently landing on another game's tile.")]
    public async Task SpawnRejectsACoordinateOffTheMapAsync()
    {
        int gameId = await SetupSecondGameAsync();

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Player player = await FirstPlayerAsync(context, gameId);
        int settlerTemplateId = (await context.UnitTemplates.SingleAsync(t => t.Code == "SETTLER")).Id;
        int unitCountBefore = await context.UnitInstances.CountAsync(t => t.GameId == gameId);

        // Nothing bounds the coordinates against the map size: the validator only requires them to be
        // non-negative, and the old arithmetic turned this into a valid id outside this game's block.
        ServiceResultBase result = await _mediator.Send(new SpawnUnitRequest(
            GameId: gameId,
            PlayerId: player.Id,
            XCoord: _MAP_WIDTH + 4,
            YCoord: _MAP_HEIGHT + 4,
            UnitTemplateId: settlerTemplateId,
            InitialStrength: _SETTLER_SPAWN_SIZE,
            HealthyCount: _SETTLER_SPAWN_SIZE,
            InjuredCount: 0));

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();

        int unitCountAfter = await verify.UnitInstances.CountAsync(t => t.GameId == gameId);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(unitCountAfter, Is.EqualTo(unitCountBefore), "No Unit is created for an off-map coordinate.");
        }
    }

    [Test, Description("A move to a coordinate past the edge of the map is refused.")]
    public async Task MoveRejectsACoordinateOffTheMapAsync()
    {
        int gameId = await SetupSecondGameAsync();

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Player player = await FirstPlayerAsync(context, gameId);
        UnitInstance unit = await context.UnitInstances.Where(t => t.GameId == gameId && t.PlayerId == player.Id).FirstAsync();

        ServiceResultBase.ServiceResult<MoveForceResult> result = await _mediator.Send(new MoveForceRequest(
            GameId: gameId,
            PlayerId: player.Id,
            UnitInstanceId: unit.Id,
            XCoord: _MAP_WIDTH + 4,
            YCoord: _MAP_HEIGHT + 4));

        Assert.That(result.HasSucceeded, Is.False, "An off-map destination is not a legal move target.");
    }

    [Test, Description("A move to a legal tile is still refused during another Player's Turn, since nothing before the handler checks whose Turn it is.")]
    public async Task MoveIsForbiddenDuringAnotherPlayersTurnAsync()
    {
        int gameId = await SetupSecondGameAsync();

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Player player = await FirstPlayerAsync(context, gameId);
        UnitInstance unit = await context.UnitInstances.Where(t => t.GameId == gameId && t.PlayerId == player.Id).FirstAsync();

        ServiceResultBase.ServiceResult<CurrentCampaignTurn> theirTurn = ServiceResultBase.ServiceResult<CurrentCampaignTurn>.Succeed(new CurrentCampaignTurn
        {
            PlayerId = player.Id + 1,
            PlayerTurnId = 1,
            CurrentRoundNumber = 1,
            FactionName = "Them"
        });

        _campaignTurnService.GetCurrentCampaignTurnAsync(gameId, Arg.Any<CancellationToken>()).Returns(theirTurn);
        _campaignTurnService.GetCurrentCampaignTurnForViewerAsync(gameId, player.Id, Arg.Any<CancellationToken>()).Returns(theirTurn);

        ServiceResultBase.ServiceResult<MoveForceResult> result = await _mediator.Send(new MoveForceRequest(
            GameId: gameId,
            PlayerId: player.Id,
            UnitInstanceId: unit.Id,
            XCoord: 0,
            YCoord: 0));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Forbidden));
            Assert.That(result.Errors, Is.EqualTo(new[] { "It is Them's turn, so you cannot move your forces yet." }));
        }
    }
}
