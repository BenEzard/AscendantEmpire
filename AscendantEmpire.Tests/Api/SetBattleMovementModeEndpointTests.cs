using System.Net;
using System.Text;

using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Features.ForceOrders.Handlers;
using AscendantEmpire.Domain.Enums.Forces;

using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

namespace AscendantEmpire.Tests.Api;

/// <summary>
/// Guards <c>PUT /force-orders/battle-movement-mode</c>: what of the body and token reaches the handler.
/// </summary>
/// <remarks>
/// No database: the mediator is substituted, so nothing below the controller runs. The test token is for Player 1 in Game 1.
/// </remarks>
[TestFixture]
public sealed class SetBattleMovementModeEndpointTests
{
    [TestCase("""{ "battleUnitId": 501, "movementMode": "Stealth" }""", HttpStatusCode.NoContent, Description = "The Player comes from the token, and the mode is read by its name.")]
    [TestCase("""{ "battleUnitId": 501 }""", HttpStatusCode.BadRequest, Description = "A body that leaves the mode out must not quietly put the group into Normal.")]
    public async Task ShouldPassOnOnlyACompleteOrderAsync(string body, HttpStatusCode expectedStatus)
    {
        IMediator mediator = Substitute.For<IMediator>();
        SetBattleMovementModeRequest? sent = null;

        mediator
            .Send(Arg.Do<SetBattleMovementModeRequest>(request => sent = request), Arg.Any<CancellationToken>())
            .Returns(ServiceResultBase.SuccessNoContent());

        await using var factory = new ApiTestFactory { ConfigureAdditionalTestServices = services => services.AddSingleton(mediator) };

        HttpResponseMessage response = await factory.CreateClientWithPermissions()
            .PutAsync("/force-orders/battle-movement-mode", new StringContent(body, Encoding.UTF8, "application/json"));

        SetBattleMovementModeRequest? expected = expectedStatus == HttpStatusCode.NoContent
            ? new SetBattleMovementModeRequest(GameId: 1, PlayerId: 1, BattleUnitId: 501, MovementMode.Stealth)
            : null;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(response.StatusCode, Is.EqualTo(expectedStatus));
            Assert.That(sent, Is.EqualTo(expected));
        }
    }
}
