using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.BackendContracts.Turns.GetCurrentCampaignTurn;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Turns.Services;

/// <summary>
/// Tests the gate every Force order passes through: the Player's own open Turn, or a refusal worded for what they were doing.
/// </summary>
[TestFixture]
internal class OwnCampaignTurnServiceTests
{
    private const int _GAME_ID = 1;
    private const int _PLAYER_ID = 2;
    private const int _OTHER_PLAYER_ID = 3;
    private const int _PLAYER_TURN_ID = 40;
    private const int _ROUND_NUMBER = 5;

    private ICampaignTurnService _campaignTurnService = null!;
    private OwnCampaignTurnService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _campaignTurnService = Substitute.For<ICampaignTurnService>();
        _service = new OwnCampaignTurnService(NullLogger<OwnCampaignTurnService>.Instance, _campaignTurnService);
    }

    [Test, Description("The Player's own open Turn comes back with the id and Round an order stamps its records with.")]
    public async Task ShouldReturnThePlayersOwnOpenTurnAsync()
    {
        TheCurrentTurnIs(_PLAYER_ID, _PLAYER_TURN_ID);

        ServiceResult<OwnCampaignTurn> result = await GetAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True);
            Assert.That(result.SuccessValue, Is.EqualTo(new OwnCampaignTurn(_PLAYER_TURN_ID, _ROUND_NUMBER)));
        }
    }

    [Test, Description("With no Turn in progress there is nothing to act in, so the order is refused in the caller's own words.")]
    public async Task ShouldRefuseWhenNoTurnIsInProgressAsync()
    {
        _campaignTurnService.GetCurrentCampaignTurnAsync(_GAME_ID, Arg.Any<CancellationToken>())
            .Returns(ServiceResult<CurrentCampaignTurn>.NotFound("No active Campaign Turn Queue."));

        AssertRefused(await GetAsync(), ServiceResultStatus.GenericError, "No turn is in progress in this game, so you cannot cancel this.");
    }

    [TestCase("Faction 3", "It is Faction 3's turn, so you cannot cancel this yet.", Description = "Another Player's Turn is forbidden rather than a generic failure, and names whose Turn it is.")]
    [TestCase("An Unknown People", "It is another people's turn, so you cannot cancel this yet.", Description = "A refusal must not name somebody the Player has not met.")]
    public async Task ShouldForbidDuringAnotherPlayersTurnAsync(string nameShownToThePlayer, string expectedError)
    {
        TheCurrentTurnIs(_OTHER_PLAYER_ID, _PLAYER_TURN_ID);

        _campaignTurnService.GetCurrentCampaignTurnForViewerAsync(_GAME_ID, _PLAYER_ID, Arg.Any<CancellationToken>())
            .Returns(ServiceResult<CurrentCampaignTurn>.Succeed(new CurrentCampaignTurn { PlayerId = _OTHER_PLAYER_ID, FactionName = nameShownToThePlayer }));

        AssertRefused(await GetAsync(), ServiceResultStatus.Forbidden, expectedError);
    }

    [Test, Description("A Turn with no open Player Turn has nothing to record against, so the order is refused rather than made unrecorded.")]
    public async Task ShouldRefuseWhenThePlayerTurnHasNotBeenOpenedAsync()
    {
        TheCurrentTurnIs(_PLAYER_ID, playerTurnId: null);

        AssertRefused(await GetAsync(), ServiceResultStatus.GenericError, "Your turn has not been opened properly, so you cannot cancel this.");
    }

    private void TheCurrentTurnIs(int playerId, int? playerTurnId)
    {
        _campaignTurnService.GetCurrentCampaignTurnAsync(_GAME_ID, Arg.Any<CancellationToken>())
            .Returns(ServiceResult<CurrentCampaignTurn>.Succeed(new CurrentCampaignTurn
            {
                PlayerId = playerId,
                PlayerTurnId = playerTurnId,
                CurrentRoundNumber = _ROUND_NUMBER,
                FactionName = $"Faction {playerId}"
            }));
    }

    private async Task<ServiceResult<OwnCampaignTurn>> GetAsync()
    {
        return await _service.GetOwnCampaignTurnAsync(_GAME_ID, _PLAYER_ID, "cancel this", CancellationToken.None);
    }

    private static void AssertRefused(ServiceResult<OwnCampaignTurn> result, ServiceResultStatus expectedStatus, string expectedError)
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(expectedStatus));
            Assert.That(result.Errors, Is.EqualTo(new[] { expectedError }));
            Assert.That(result.SuccessValue, Is.Null);
        }
    }
}
