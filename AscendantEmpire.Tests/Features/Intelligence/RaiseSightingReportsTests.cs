using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Intelligence.Services;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline;
using AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.EndTurn;
using AscendantEmpire.Domain.Enums.Turns;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

namespace AscendantEmpire.Tests.Features.Intelligence;

/// <summary>
/// Tests for <see cref="RaiseSightingReports"/>, the end-of-turn process that runs the Force, Structure and combat sightings steps.
/// </summary>
/// <remarks>
/// No database: all three sightings steps are substituted, because what is pinned here is only how their outcomes decide whether the Turn may end.
/// </remarks>
[TestFixture]
internal class RaiseSightingReportsTests
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 2;
    private const int _PLAYER_TURN_ID = 40;

    private IForceSightingFoldService _forceSightingFoldService = null!;
    private IStructureSightingFoldService _structureSightingFoldService = null!;
    private ICombatSightingFoldService _combatSightingFoldService = null!;
    private RaiseSightingReports _process = null!;

    /// <summary>The caller's context. Never queried, so it has no provider.</summary>
    private AscendantEmpireContext _context = null!;

    [SetUp]
    public void SetUpProcess()
    {
        _context = new AscendantEmpireContext(new DbContextOptions<AscendantEmpireContext>());

        _forceSightingFoldService = Substitute.For<IForceSightingFoldService>();
        _structureSightingFoldService = Substitute.For<IStructureSightingFoldService>();
        _combatSightingFoldService = Substitute.For<ICombatSightingFoldService>();

        // Every step succeeds unless a test says otherwise.
        _forceSightingFoldService.FoldTurnAsync(_context, _GAME_ID, _PLAYER_TURN_ID, _PLAYER_ID, Arg.Any<CancellationToken>()).Returns(ServiceResultBase.Succeed());
        _structureSightingFoldService.FoldTurnAsync(_context, _GAME_ID, _PLAYER_TURN_ID, _PLAYER_ID, Arg.Any<CancellationToken>()).Returns(ServiceResultBase.Succeed());
        _combatSightingFoldService.FoldTurnAsync(_context, _GAME_ID, _PLAYER_TURN_ID, _PLAYER_ID, Arg.Any<CancellationToken>()).Returns(ServiceResultBase.Succeed());

        _process = new RaiseSightingReports(_forceSightingFoldService, _structureSightingFoldService, _combatSightingFoldService, NullLogger<RaiseSightingReports>.Instance);
    }

    [TearDown]
    public void DisposeContext()
    {
        _context.Dispose();
    }

    private TurnPipelineContextData EndOfTurn(int? playerTurnId)
    {
        return new TurnPipelineContextData(TurnPipelineType.EndCampaignTurn, _GAME_ID, _PLAYER_ID, currentRoundNumber: 1) { PlayerTurnId = playerTurnId, SharedDbContext = _context };
    }

    [Test, Description("Raising sightings against a guessed Turn would file them under the wrong one, so a context without a Turn refuses the end of Turn instead.")]
    public async Task ShouldRefuseToEndTheTurnWhenTheContextHasNoPlayerTurnAsync()
    {
        string error = await _process.ProcessAsync(EndOfTurn(playerTurnId: null));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(error, Is.Not.Empty);
            await _forceSightingFoldService.DidNotReceiveWithAnyArgs().FoldTurnAsync(default!, default, default, default);
            await _structureSightingFoldService.DidNotReceiveWithAnyArgs().FoldTurnAsync(default!, default, default, default);
            await _combatSightingFoldService.DidNotReceiveWithAnyArgs().FoldTurnAsync(default!, default, default, default);
        }
    }

    [Test, Description("If the Force sightings cannot be raised the Turn does not end, because ending it anyway would lose them for good with nothing to raise them later.")]
    public async Task ShouldRefuseToEndTheTurnWhenTheForceSightingsCannotBeRaisedAsync()
    {
        _forceSightingFoldService.FoldTurnAsync(_context, _GAME_ID, _PLAYER_TURN_ID, _PLAYER_ID, Arg.Any<CancellationToken>()).Returns(ServiceResultBase.Fail("The database went away."));

        string error = await _process.ProcessAsync(EndOfTurn(_PLAYER_TURN_ID));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(error, Does.Contain("has not ended"));
            Assert.That(error, Does.Contain("The database went away."), "The step's own reason travels with the refusal.");
            await _structureSightingFoldService.DidNotReceiveWithAnyArgs().FoldTurnAsync(default!, default, default, default);
        }
    }

    [Test, Description("If the Structure sightings cannot be raised the Turn does not end either, for the same reason, even though the Force sightings were raised.")]
    public async Task ShouldRefuseToEndTheTurnWhenTheStructureSightingsCannotBeRaisedAsync()
    {
        _structureSightingFoldService.FoldTurnAsync(_context, _GAME_ID, _PLAYER_TURN_ID, _PLAYER_ID, Arg.Any<CancellationToken>()).Returns(ServiceResultBase.Fail("The database went away."));

        string error = await _process.ProcessAsync(EndOfTurn(_PLAYER_TURN_ID));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(error, Does.Contain("Structure sighting reports"));
            Assert.That(error, Does.Contain("has not ended"));
            Assert.That(error, Does.Contain("The database went away."));
            await _combatSightingFoldService.DidNotReceiveWithAnyArgs().FoldTurnAsync(default!, default, default, default);
        }
    }

    [Test, Description("If the combat sightings cannot be raised the Turn does not end either, even though the Force and Structure sightings were raised.")]
    public async Task ShouldRefuseToEndTheTurnWhenTheCombatSightingsCannotBeRaisedAsync()
    {
        _combatSightingFoldService.FoldTurnAsync(_context, _GAME_ID, _PLAYER_TURN_ID, _PLAYER_ID, Arg.Any<CancellationToken>()).Returns(ServiceResultBase.Fail("The database went away."));

        string error = await _process.ProcessAsync(EndOfTurn(_PLAYER_TURN_ID));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(error, Does.Contain("Combat sighting reports"));
            Assert.That(error, Does.Contain("has not ended"));
            Assert.That(error, Does.Contain("The database went away."));
        }
    }

    [Test, Description("Once all three kinds of sighting are raised for the ending Turn, on behalf of the Player whose Turn it is, the Turn is free to end.")]
    public async Task ShouldLetTheTurnEndWhenTheSightingsAreRaisedAsync()
    {
        string error = await _process.ProcessAsync(EndOfTurn(_PLAYER_TURN_ID));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(error, Is.Empty);
            await _forceSightingFoldService.Received(1).FoldTurnAsync(_context, _GAME_ID, _PLAYER_TURN_ID, _PLAYER_ID, Arg.Any<CancellationToken>());
            await _structureSightingFoldService.Received(1).FoldTurnAsync(_context, _GAME_ID, _PLAYER_TURN_ID, _PLAYER_ID, Arg.Any<CancellationToken>());
            await _combatSightingFoldService.Received(1).FoldTurnAsync(_context, _GAME_ID, _PLAYER_TURN_ID, _PLAYER_ID, Arg.Any<CancellationToken>());
        }
    }
}
