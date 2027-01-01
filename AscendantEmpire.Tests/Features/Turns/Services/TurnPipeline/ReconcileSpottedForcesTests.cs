using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Maps.MapResources.Services;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.StartRound;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Enums.Turns;
using AscendantEmpire.Tests.Features.Maps.CampaignMaps;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Turns.Services.TurnPipeline;

/// <summary>
/// Tests for <see cref="ReconcileSpottedForces"/>, the start-of-Round host of the spotting pass.
/// </summary>
/// <remarks>
/// The pass itself is pinned in <c>SpottingServiceTests</c>; here it is substituted, and what is tested is that the process saves what it wrote, reports a
/// failure, and runs before the harvest.
/// </remarks>
[TestFixture]
internal class ReconcileSpottedForcesTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _ROUND = 4;

    private ISpottingService _spottingService = null!;
    private IPlayerMapResourceDiscoveryService _mapResourceDiscoveryService = null!;
    private ReconcileSpottedForces _process = null!;

    [SetUp]
    public void SetUp()
    {
        _spottingService = Substitute.For<ISpottingService>();
        _mapResourceDiscoveryService = Substitute.For<IPlayerMapResourceDiscoveryService>();
        _process = new ReconcileSpottedForces(_spottingService, _mapResourceDiscoveryService, NullLogger<ReconcileSpottedForces>.Instance);
    }

    [Test, Description("What the pass adds to the context is saved, since the service leaves the unit of work to its caller.")]
    public async Task ShouldSaveWhatThePassWroteAsync()
    {
        _spottingService.ReconcileRoundAsync(Arg.Any<AscendantEmpireContext>(), _GAME_ID, _ROUND, Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                call.Arg<AscendantEmpireContext>().PlayerSpottedForces.Add(new PlayerSpottedForce { GameId = _GAME_ID, PlayerId = 2, UnitInstanceId = 1, SpottedAtRound = _ROUND });
                return ServiceResult<IReadOnlyCollection<ObserverFieldOfView>>.Succeed([]);
            });

        string error = await _process.ProcessAsync(Context());

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(error, Is.Empty);
            Assert.That(await context.PlayerSpottedForces.CountAsync(), Is.EqualTo(1));
        }
    }

    [Test, Description("MapResources are searched for with the views spotting worked out, and what is found is saved with it.")]
    public async Task ShouldSaveWhatIsDiscoveredWithTheSharedViewsAsync()
    {
        ObserverFieldOfView[] views = [new ObserverFieldOfView(SightTestData.Unit(id: 1, playerId: 2, x: 0, y: 0, sightRange: 1), [])];

        _spottingService.ReconcileRoundAsync(Arg.Any<AscendantEmpireContext>(), _GAME_ID, _ROUND, Arg.Any<CancellationToken>())
            .Returns(ServiceResult<IReadOnlyCollection<ObserverFieldOfView>>.Succeed(views));

        _mapResourceDiscoveryService
            .When(service => service.DiscoverForRoundAsync(Arg.Any<AscendantEmpireContext>(), _GAME_ID, _ROUND, views, Arg.Any<CancellationToken>()))
            .Do(call => call.Arg<AscendantEmpireContext>().PlayerKnownMapResources.Add(new PlayerKnownMapResource { GameId = _GAME_ID, PlayerId = 2, MapResourceInstanceId = 1 }));

        await _process.ProcessAsync(Context());

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Assert.That(await context.PlayerKnownMapResources.CountAsync(), Is.EqualTo(1));
    }

    [Test, Description("A failed pass stops the Round from starting and saves nothing, rather than opening a Round on half-reconciled vision.")]
    public async Task ShouldReportAFailedPassAsync()
    {
        _spottingService.ReconcileRoundAsync(Arg.Any<AscendantEmpireContext>(), _GAME_ID, _ROUND, Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                call.Arg<AscendantEmpireContext>().PlayerSpottedForces.Add(new PlayerSpottedForce { GameId = _GAME_ID, PlayerId = 2, UnitInstanceId = 1, SpottedAtRound = _ROUND });
                return ServiceResult<IReadOnlyCollection<ObserverFieldOfView>>.Fail("No geometry.");
            });

        string error = await _process.ProcessAsync(Context());

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(error, Does.Contain("No geometry."));
            Assert.That(await context.PlayerSpottedForces.AnyAsync(), Is.False);
        }
    }

    [Test, Description("Spotting runs before the harvest, so a Round's vision reflects where everybody stood when the last Round ended.")]
    public void ShouldRunBeforeTheHarvest()
    {
        Assert.That(_process.ExecutionOrder, Is.LessThan((int)StartCampaignRoundProcessOrder.HarvestSettlementTerritory));
    }

    private TurnPipelineContextData Context()
    {
        return new TurnPipelineContextData(TurnPipelineType.StartCampaignRound, _GAME_ID, _ROUND) { SharedDbContext = OpenCallersContext() };
    }
}
