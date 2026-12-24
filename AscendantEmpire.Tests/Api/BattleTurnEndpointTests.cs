using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Features.Turns.Handlers;
using AscendantEmpire.Application.Features.Turns.Services.EndCampaignTurnPossibleActions;
using AscendantEmpire.BackendContracts.Turns.GetCurrentBattleTurn;
using AscendantEmpire.Domain.Enums.Turns;

using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Api;

/// <summary>
/// Guards the battle turn routes on <c>TurnController</c>: what reaches the handlers from the URL and token, and what reaches the client.
/// </summary>
/// <remarks>
/// No database: the mediator is substituted, so nothing below the controller runs. The test token is for Player 1 in Game 1.
/// </remarks>
[TestFixture]
public sealed class BattleTurnEndpointTests
{
    private IMediator _mediator = null!;
    private ApiTestFactory _factory = null!;

    [SetUp]
    public void SetUp()
    {
        _mediator = Substitute.For<IMediator>();
        _factory = new ApiTestFactory { ConfigureAdditionalTestServices = services => services.AddSingleton(_mediator) };
    }

    [TearDown]
    public void TearDown()
    {
        _factory.Dispose();
    }

    [Test, Description("The battle comes from the URL and the Player from the token, and every field the turn indicator reads reaches the wire.")]
    public async Task GetCurrentBattleTurn_ReportsTheTurn()
    {
        _mediator
            .Send(new GetCurrentBattleTurnRequest(GameId: 1, PlayerId: 1, BattleId: 42), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<CurrentBattleTurn>.Succeed(new CurrentBattleTurn { BattleId = 42, PlayerId = 1, FactionName = "Rome", TurnOrder = 2, RoundNumber = 3, IsYourTurn = true }));

        HttpResponseMessage response = await _factory.CreateClientWithPermissions().GetAsync("/turn/battles/42");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        JsonNode body = (await response.Content.ReadFromJsonAsync<JsonNode>())!;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(body["battleId"]!.GetValue<int>(), Is.EqualTo(42));
            Assert.That(body["playerId"]!.GetValue<int>(), Is.EqualTo(1));
            Assert.That(body["factionName"]!.GetValue<string>(), Is.EqualTo("Rome"));
            Assert.That(body["turnOrder"]!.GetValue<int>(), Is.EqualTo(2));
            Assert.That(body["roundNumber"]!.GetValue<int>(), Is.EqualTo(3));
            Assert.That(body["isYourTurn"]!.GetValue<bool>(), Is.True);
        }
    }

    [TestCase("/turn/battles/42/end-turn", false, Description = "Without force the Player is asked first, so a Turn is never ended by leaving the flag off.")]
    [TestCase("/turn/battles/42/end-turn?force=true", true, Description = "The Player's choice to end anyway reaches the handler.")]
    public async Task EndBattleTurn_PassesOnWhetherToForceAndReportsWhatIsLeft(string url, bool force)
    {
        _mediator
            .Send(new EndBattleTurnRequest(GameId: 1, PlayerId: 1, BattleId: 42, force), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<EndBattleTurnOutcome>.Succeed(new EndBattleTurnOutcome
            {
                TurnEnded = false,
                PossibleActions = [new PossibleAction { Type = PossibleActionType.ForceNeedsOrders, Description = "Settler (2/3)", Id = 7 }]
            }));

        HttpResponseMessage response = await _factory.CreateClientWithPermissions().PostAsync(url, content: null);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        JsonNode body = (await response.Content.ReadFromJsonAsync<JsonNode>())!;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(body["turnEnded"]!.GetValue<bool>(), Is.False);
            Assert.That(body["possibleActions"]!.AsArray().Single()!["id"]!.GetValue<int>(), Is.EqualTo(7));
            Assert.That(body["possibleActions"]!.AsArray().Single()!["type"]!.GetValue<string>(), Is.EqualTo("ForceNeedsOrders"));
        }
    }

    [Test, Description("Ending somebody else's battle Turn answers 400 with the reason, as the campaign route does.")]
    public async Task EndBattleTurn_AnswersBadRequestWhenRefused()
    {
        _mediator
            .Send(Arg.Any<EndBattleTurnRequest>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<EndBattleTurnOutcome>.Fail("It is not Player Id 1's battle Turn."));

        HttpResponseMessage response = await _factory.CreateClientWithPermissions().PostAsync("/turn/battles/42/end-turn", content: null);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }
}
