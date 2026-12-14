using FluentAssertions;

using Microsoft.Extensions.DependencyInjection;

using Swashbuckle.AspNetCore.Swagger;

namespace AscendantEmpire.Tests.Api;

/// <summary>
/// Guards that the Swagger generator is only registered where the Swagger middleware is there to use it.
/// </summary>
[TestFixture]
public sealed class SwaggerRegistrationTests
{
    [Test, Description("Outside Development nothing serves the Swagger document, so the generator must not be registered either.")]
    public void SwaggerGenerator_IsNotRegistered_OutsideDevelopment()
    {
        using ApiTestFactory factory = new();

        ISwaggerProvider? swaggerProvider = factory.Services.GetService<ISwaggerProvider>();

        swaggerProvider.Should().BeNull("the test host does not run as Development");
    }
}
