using System.Net;
using System.Text;

using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Features.ForceOrders.Handlers;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

namespace AscendantEmpire.Tests.Api;

/// <summary>
/// Guards <c>POST /force-orders/battle-step</c>: what of the body and token reaches the handler.
/// </summary>
/// <remarks>
/// No database: the mediator is substituted, so nothing below the controller runs. The test token is for Player 1 in Game 1.
/// </remarks>
[TestFixture]
public sealed class StepBattleForceEndpointTests
{
    [Test, Description("The Player comes from the token, and the direction is read by its name.")]
    public async Task ShouldPassOnTheForceAndDirectionAsync()
    {
        IMediator mediator = Substitute.For<IMediator>();
        StepBattleForceRequest? sent = null;

        mediator
            .Send(Arg.Do<StepBattleForceRequest>(request => sent = request), Arg.Any<CancellationToken>())
            .Returns(ServiceResultBase.SuccessNoContent());

        await using var factory = new ApiTestFactory { ConfigureAdditionalTestServices = services => services.AddSingleton(mediator) };

        HttpResponseMessage response = await factory.CreateClientWithPermissions()
            .PostAsync("/force-orders/battle-step", new StringContent("""{ "battleUnitId": 501, "direction": "SouthWest" }""", Encoding.UTF8, "application/json"));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(sent, Is.EqualTo(new StepBattleForceRequest(GameId: 1, PlayerId: 1, BattleUnitId: 501, MoveDirection.SouthWest)));
        }
    }
}
