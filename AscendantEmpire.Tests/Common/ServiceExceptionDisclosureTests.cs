using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Game.Services;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Maps.MapGallery.Services;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.BackendContracts.CampaignMaps;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace AscendantEmpire.Tests.Common;

/// <summary>
/// Pins that a service never turns an unexpected exception into a result carrying the exception's own message.
/// </summary>
/// <remarks>
/// Letting the exception go is what hands it to the mediator pipeline or the API's global handler, which log it and answer with a reference. The one service whose
/// caller carries on after a failure still answers with a result, and is held to saying nothing about the cause.
/// </remarks>
[TestFixture]
internal class ServiceExceptionDisclosureTests
{
    private const int _GAME_ID = 1;

    private static readonly CampaignMapGeometry _GEOMETRY = new(CampaignMapOffsetId: 100, Width: 10, Height: 8, WrapsHorizontally: false, WrapsVertically: false);

    private IDbContextFactory<AscendantEmpireContext> _failingFactory = null!;
    private AscendantEmpireContext _disposedContext = null!;

    [SetUp]
    public void SetUp()
    {
        _failingFactory = Substitute.For<IDbContextFactory<AscendantEmpireContext>>();
        _failingFactory.CreateDbContextAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new TimeoutException("Login failed for user 'sa'."));

        _disposedContext = new AscendantEmpireContext(new DbContextOptionsBuilder<AscendantEmpireContext>().UseInMemoryDatabase(nameof(ServiceExceptionDisclosureTests)).Options);
        _disposedContext.Dispose();
    }

    [TearDown]
    public void TearDown()
    {
        _disposedContext.Dispose();
    }

    private CampaignTurnService BuildTurnService() => new(NullLogger<CampaignTurnService>.Instance, _failingFactory);

    private FieldOfViewService BuildFieldOfViewService(ISightDataReader reader) => new(NullLogger<FieldOfViewService>.Instance, _failingFactory, reader, []);

    private TileTerritoryService BuildTerritoryService(IGameContextService gameContextService)
        => new(NullLogger<TileTerritoryService>.Instance, _failingFactory, Substitute.For<ICampaignTerritoryReader>(), gameContextService);

    [Test, Description("The current turn is served straight from this service by GET /turn/campaign, so its message would reach the browser.")]
    public async Task ShouldLetAFailureReadingTheCurrentTurnGoAsync()
    {
        await Assert.ThrowsAsync<TimeoutException>(() => BuildTurnService().GetCurrentCampaignTurnAsync(_GAME_ID));
    }

    [Test, Description("A failure finding who plays next is left to the mediator pipeline rather than described in the result.")]
    public async Task ShouldLetAFailureReadingTheNextTurnGoAsync()
    {
        await Assert.ThrowsAsync<TimeoutException>(() => BuildTurnService().GetNextCampaignTurnAsync(_GAME_ID, turnOrderOfLastPlayer: 1));
    }

    [Test, Description("A failure finding who leads the Round is left to the round service, which catches it and says nothing about the cause.")]
    public async Task ShouldLetAFailureReadingTheFirstTurnGoAsync()
    {
        await Assert.ThrowsAsync<ObjectDisposedException>(() => BuildTurnService().GetFirstCampaignTurnAsync(_disposedContext, _GAME_ID));
    }

    [Test, Description("A failure loading a Player's Observers is left to the mediator pipeline, because the map handlers return this service's errors to the client.")]
    public async Task ShouldLetAFailureReadingAPlayersFieldOfViewGoAsync()
    {
        FieldOfViewService service = BuildFieldOfViewService(Substitute.For<ISightDataReader>());

        await Assert.ThrowsAsync<TimeoutException>(() => service.GetPlayerFieldOfViewAsync(_GAME_ID, playerId: 2, _GEOMETRY));
    }

    [Test, Description("A failure reading terrain is left to the mediator pipeline, because the map handlers return this service's errors to the client.")]
    public async Task ShouldLetAFailureReadingTerrainGoAsync()
    {
        ISightDataReader reader = Substitute.For<ISightDataReader>();
        reader.GetTerrainAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<int>(), Arg.Any<IEnumerable<int>>(), Arg.Any<CancellationToken>()).ThrowsAsync(new TimeoutException());

        FieldOfViewService service = BuildFieldOfViewService(reader);

        await Assert.ThrowsAsync<TimeoutException>(() => service.GetFieldOfViewAsync(_disposedContext, _GAME_ID, _GEOMETRY, [Features.Maps.CampaignMaps.SightTestData.Unit(1, 2, 5, 4, 1)]));
    }

    [TestCase(false, Description = "A failure opening the database is left to the sighting folds, which catch it and say nothing about the cause.")]
    [TestCase(true, Description = "A failure on a caller's own context is left to the sighting folds in the same way.")]
    public async Task ShouldLetAFailureLookingForWitnessesGoAsync(bool useCallersContext)
    {
        ICoalitionResolver coalitionResolver = Substitute.For<ICoalitionResolver>();
        coalitionResolver.ResolveAsync(Arg.Any<AscendantEmpireContext>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).ThrowsAsync(new TimeoutException());

        WitnessService service = new(
            NullLogger<WitnessService>.Instance,
            _failingFactory,
            Substitute.For<ISightDataReader>(),
            coalitionResolver,
            Substitute.For<IFieldOfViewService>());

        WitnessQuery query = new()
        {
            GameId = _GAME_ID,
            PlayerTurnId = 1,
            ExcludedPlayerIds = [],
            Probes = [new WitnessProbe { Key = 1, Location = new Coord(1, 1), TurnSequence = 1 }]
        };

        await Assert.ThrowsAsync<TimeoutException>(() => useCallersContext ? service.FindWitnessesAsync(_disposedContext, query) : service.FindWitnessesAsync(query));
    }

    [TestCase(false, Description = "A failure opening the database is left to the turn pipeline, which still stops the Round ending.")]
    [TestCase(true, Description = "A failure on a caller's own context is left to the turn pipeline in the same way.")]
    public async Task ShouldLetAFailureResolvingTerritoryGoAsync(bool useCallersContext)
    {
        IGameContextService gameContextService = Substitute.For<IGameContextService>();
        gameContextService.GetGameContexts(Arg.Any<int?>(), Arg.Any<int?>(), Arg.Any<CancellationToken>()).ThrowsAsync(new TimeoutException());

        TileTerritoryService service = BuildTerritoryService(gameContextService);

        await Assert.ThrowsAsync<TimeoutException>(() => useCallersContext ? service.ResolveGameTerritoryAsync(_disposedContext, _GAME_ID) : service.ResolveGameTerritoryAsync(_GAME_ID));
    }

    [Test, Description("Writing territory still answers with a failed result, because a completing Structure logs it and carries on, but the result does not say why.")]
    public async Task ShouldNotDescribeAFailureWritingTerritoryAsync()
    {
        TerritoryChanges changes = TerritoryChanges.Empty with { HasClaimsWrites = new Dictionary<int, bool> { [1] = true } };

        ServiceResultBase result = await BuildTerritoryService(Substitute.For<IGameContextService>()).ApplyAsync(_disposedContext, _GAME_ID, changes);

        Assert.That(result.Errors, Is.EqualTo(new[] { "An error occurred while writing a Game's tile territory." }));
    }

    [Test, Description("A failure reading a gallery map is left to game setup, which catches it and says nothing about the cause.")]
    public async Task ShouldLetAFailureReadingGalleryMapPropertiesGoAsync()
    {
        CampaignMapGalleryService service = new(NullLogger<CampaignMapGalleryService>.Instance, _failingFactory);

        await Assert.ThrowsAsync<TimeoutException>(() => service.GetCampaignMapGalleryProperties(1, CancellationToken.None));
    }
}
