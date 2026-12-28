using System.Net;
using System.Text;

using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Features.ForceOrders.Handlers;

using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

namespace AscendantEmpire.Tests.Api;

/// <summary>
/// Guards <c>PUT /force-orders/battle-groups</c>: what of the body and token reaches the handler.
/// </summary>
/// <remarks>
/// No database: the mediator is substituted, so nothing below the controller runs. The test token is for Player 1 in Game 1.
/// </remarks>
[TestFixture]
public sealed class SetBattleGroupsEndpointTests
{
    [Test, Description("The Player comes from the token, and the groups in the body reach the handler as they were sent.")]
    public async Task SetBattleGroups_PassesOnEveryGroup()
    {
        IMediator mediator = Substitute.For<IMediator>();
        SetBattleGroupsRequest? sent = null;

        mediator
            .Send(Arg.Do<SetBattleGroupsRequest>(request => sent = request), Arg.Any<CancellationToken>())
            .Returns(ServiceResultBase.SuccessNoContent());

        await using var factory = new ApiTestFactory { ConfigureAdditionalTestServices = services => services.AddSingleton(mediator) };

        HttpResponseMessage response = await factory.CreateClientWithPermissions()
            .PutAsync("/force-orders/battle-groups", new StringContent(
                """{ "groups": [{ "pieces": [{ "unitInstanceId": 1, "size": 30 }, { "unitInstanceId": 3, "size": 50 }] }, { "pieces": [{ "unitInstanceId": 1, "size": 20 }] }] }""",
                Encoding.UTF8,
                "application/json"));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));

        using (Assert.EnterMultipleScope())
        {
            Assert.That((sent!.GameId, sent.PlayerId), Is.EqualTo((1, 1)));
            Assert.That(sent.Groups.Select(group => group.Pieces.Select(piece => (piece.UnitInstanceId, piece.Size)).ToArray()), Is.EqualTo(new (int, int)[][] { [(1, 30), (3, 50)], [(1, 20)] }));
        }
    }
}
