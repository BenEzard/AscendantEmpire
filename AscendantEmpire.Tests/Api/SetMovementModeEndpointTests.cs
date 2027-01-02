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
/// Guards <c>PUT /force-orders/movement-mode</c>: what of the body and token reaches the handler.
/// </summary>
/// <remarks>
/// No database: the mediator is substituted, so nothing below the controller runs. The test token is for Player 1 in Game 1.
/// </remarks>
[TestFixture]
public sealed class SetMovementModeEndpointTests
{
    private IMediator _mediator = null!;
    private SetMovementModeRequest? _sent;

    [SetUp]
    public void SetUp()
    {
        _sent = null;
        _mediator = Substitute.For<IMediator>();
        _mediator
            .Send(Arg.Do<SetMovementModeRequest>(request => _sent = request), Arg.Any<CancellationToken>())
            .Returns(ServiceResultBase.SuccessNoContent());
    }

    [Test, Description("The Player comes from the token, and every mode is read by its name.")]
    public async Task ShouldPassOnTheForcesAndModeAsync([Values] MovementMode mode)
    {
        HttpStatusCode status = await PutAsync($$"""{ "unitInstanceIds": [5, 7], "movementMode": "{{mode}}" }""");

        Assert.That(status, Is.EqualTo(HttpStatusCode.NoContent));

        using (Assert.EnterMultipleScope())
        {
            Assert.That((_sent!.GameId, _sent.PlayerId, _sent.MovementMode), Is.EqualTo((1, 1, mode)));
            Assert.That(_sent.UnitInstanceIds, Is.EqualTo(new[] { 5, 7 }));
        }
    }

    [Test, Description("A body that leaves the mode out must not quietly put the Forces into Normal.")]
    public async Task ShouldRefuseABodyWithNoModeAsync()
    {
        HttpStatusCode status = await PutAsync("""{ "unitInstanceIds": [5] }""");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(status, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(_sent, Is.Null);
        }
    }

    private async Task<HttpStatusCode> PutAsync(string body)
    {
        await using var factory = new ApiTestFactory { ConfigureAdditionalTestServices = services => services.AddSingleton(_mediator) };

        HttpResponseMessage response = await factory.CreateClientWithPermissions()
            .PutAsync("/force-orders/movement-mode", new StringContent(body, Encoding.UTF8, "application/json"));

        return response.StatusCode;
    }
}
