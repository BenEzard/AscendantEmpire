using System.Net;
using System.Text;

using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Features.ForceOrders.Handlers;

using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

namespace AscendantEmpire.Tests.Api;

/// <summary>
/// Guards <c>POST /force-orders/deploy</c>: what of the body and token reaches the handler.
/// </summary>
/// <remarks>
/// No database: the mediator is substituted, so nothing below the controller runs. The test token is for Player 1 in Game 1.
/// </remarks>
[TestFixture]
public sealed class DeployForceEndpointTests
{
    [Test, Description("The Player comes from the token, and the units and tile in the body reach the handler as they were sent.")]
    public async Task ShouldPassOnTheUnitsAndTileAsync()
    {
        IMediator mediator = Substitute.For<IMediator>();
        DeployForceRequest? sent = null;

        mediator
            .Send(Arg.Do<DeployForceRequest>(request => sent = request), Arg.Any<CancellationToken>())
            .Returns(ServiceResultBase.SuccessNoContent());

        await using var factory = new ApiTestFactory { ConfigureAdditionalTestServices = services => services.AddSingleton(mediator) };

        HttpResponseMessage response = await factory.CreateClientWithPermissions()
            .PostAsync("/force-orders/deploy", new StringContent("""{ "battleUnitIds": [501, 502], "x": 2, "y": 7 }""", Encoding.UTF8, "application/json"));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));

        using (Assert.EnterMultipleScope())
        {
            Assert.That((sent!.GameId, sent.PlayerId, sent.X, sent.Y), Is.EqualTo((1, 1, 2, 7)));
            Assert.That(sent.BattleUnitIds, Is.EqualTo(new[] { 501, 502 }));
        }
    }
}
