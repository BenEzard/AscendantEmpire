using System.Net;
using System.Text;

using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Features.ForceOrders.Handlers;
using AscendantEmpire.BackendContracts.ForceOrders.SplitForce;

using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

namespace AscendantEmpire.Tests.Api;

/// <summary>
/// Guards <c>POST /force-orders/split-formations</c>: what of the body and token reaches the handler.
/// </summary>
/// <remarks>
/// No database: the mediator is substituted, so nothing below the controller runs. The test token is for Player 1 in Game 1.
/// </remarks>
[TestFixture]
public sealed class SplitFormationsEndpointTests
{
    [Test, Description("The Player comes from the token, and every Unit, size and original flag in the body reaches the handler.")]
    public async Task SplitFormations_PassesOnTheWholeDivision()
    {
        IMediator mediator = Substitute.For<IMediator>();
        SplitFormationsRequest? sent = null;

        mediator
            .Send(Arg.Do<SplitFormationsRequest>(request => sent = request), Arg.Any<CancellationToken>())
            .Returns(ServiceResultBase.SuccessNoContent());

        await using var factory = new ApiTestFactory { ConfigureAdditionalTestServices = services => services.AddSingleton(mediator) };

        const string body = """
            { "unitInstanceIds": [1, 2],
              "groups": [
                { "pieces": [ { "unitInstanceId": 1, "size": 30, "keepsOriginal": true } ] },
                { "pieces": [ { "unitInstanceId": 1, "size": 20, "keepsOriginal": false }, { "unitInstanceId": 2, "size": 10, "keepsOriginal": true } ] } ] }
            """;

        HttpResponseMessage response = await factory.CreateClientWithPermissions()
            .PostAsync("/force-orders/split-formations", new StringContent(body, Encoding.UTF8, "application/json"));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));

        using (Assert.EnterMultipleScope())
        {
            Assert.That((sent!.GameId, sent.PlayerId), Is.EqualTo((1, 1)));
            Assert.That(sent.UnitInstanceIds, Is.EqualTo(new[] { 1, 2 }));
            Assert.That(sent.Groups.Select(group => group.Pieces.Count), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(sent.Groups.SelectMany(group => group.Pieces), Is.EqualTo(new[]
            {
                new SplitFormationsPiece { UnitInstanceId = 1, Size = 30, KeepsOriginal = true },
                new SplitFormationsPiece { UnitInstanceId = 1, Size = 20, KeepsOriginal = false },
                new SplitFormationsPiece { UnitInstanceId = 2, Size = 10, KeepsOriginal = true }
            }));
        }
    }
}
