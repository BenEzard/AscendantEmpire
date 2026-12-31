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
/// Guards <c>POST /force-orders/battle-split</c>: what of the body and token reaches the handler.
/// </summary>
/// <remarks>
/// No database: the mediator is substituted, so nothing below the controller runs. The test token is for Player 1 in Game 1.
/// </remarks>
[TestFixture]
public sealed class SplitBattleForceEndpointTests
{
    [Test, Description("The Player comes from the token, and the part with no direction is the one that stays.")]
    public async Task ShouldPassOnThePartsAsync()
    {
        IMediator mediator = Substitute.For<IMediator>();
        SplitBattleForceRequest? sent = null;

        mediator
            .Send(Arg.Do<SplitBattleForceRequest>(request => sent = request), Arg.Any<CancellationToken>())
            .Returns(ServiceResultBase.SuccessNoContent());

        await using var factory = new ApiTestFactory { ConfigureAdditionalTestServices = services => services.AddSingleton(mediator) };

        const string body = """
            {
                "parts": [
                    { "pieces": [{ "battleUnitId": 501, "size": 40 }], "direction": null },
                    { "pieces": [{ "battleUnitId": 501, "size": 10 }, { "battleUnitId": 502, "size": 50 }], "direction": "SouthWest" }
                ]
            }
            """;

        HttpResponseMessage response = await factory.CreateClientWithPermissions()
            .PostAsync("/force-orders/battle-split", new StringContent(body, Encoding.UTF8, "application/json"));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That((sent?.GameId, sent?.PlayerId), Is.EqualTo(((int?)1, (int?)1)));
            Assert.That(sent?.Parts.Select(part => part.Direction), Is.EqualTo(new MoveDirection?[] { null, MoveDirection.SouthWest }));
            Assert.That(sent?.Parts.Select(part => part.Pieces.Select(piece => (piece.BattleUnitId, piece.Size))), Is.EqualTo(new[] { new[] { (501, 40) }, [(501, 10), (502, 50)] }));
        }
    }
}
