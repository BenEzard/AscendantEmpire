using AscendantEmpire.Api.Authentication;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using System.Net;
using System.Net.Http.Json;

namespace AscendantEmpire.Tests.Api;

/// <summary>
/// Guards the two Microsoft sign-in endpoints' gatekeeping: they disappear when the server isn't configured, and refuse a bad Microsoft token before anything
/// else happens.
/// </summary>
/// <remarks>
/// No database, on <see cref="ApiTestFactory"/>: both outcomes are decided before a handler runs. The test host has no <c>MicrosoftSignIn</c> section, which is
/// exactly the unconfigured case; the configured fixture swaps in settings and a validator that rejects every token, so no call reaches Microsoft.
/// </remarks>
[TestFixture]
public sealed class MicrosoftSignInEndpointTests
{
    private ApiTestFactory _unconfiguredFactory = null!;
    private ApiTestFactory _configuredFactory = null!;

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        _unconfiguredFactory = new ApiTestFactory();

        _configuredFactory = new ApiTestFactory
        {
            ConfigureAdditionalTestServices = services =>
            {
                services.AddSingleton(Options.Create(new MicrosoftSignInSettings { ApiClientId = "api-client-id", WebClientId = "web-client-id" }));
                services.AddSingleton<IMicrosoftAccessTokenValidator, RejectingTokenValidator>();
            },
        };
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _unconfiguredFactory.Dispose();
        _configuredFactory.Dispose();
    }

    #region Not configured

    [Test, Description("With no MicrosoftSignIn settings the sign-in endpoint answers 404, not 500, so a server without Microsoft sign-in just doesn't offer it.")]
    public async Task MicrosoftSignIn_ShouldReturnNotFoundWhenNotConfiguredAsync()
    {
        using HttpClient client = _unconfiguredFactory.CreateAnonymousClient();

        using HttpResponseMessage response = await client.PostAsJsonAsync("/auth/microsoft", new { accessToken = "x" });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test, Description("With no MicrosoftSignIn settings the complete endpoint answers 404 too, so a sign-up can't be finished where sign-in doesn't exist.")]
    public async Task CompleteMicrosoftSignUp_ShouldReturnNotFoundWhenNotConfiguredAsync()
    {
        using HttpClient client = _unconfiguredFactory.CreateAnonymousClient();

        using HttpResponseMessage response = await client.PostAsJsonAsync("/auth/microsoft/complete", new { accessToken = "x", username = "alice" });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    #endregion

    #region Invalid token

    [Test, Description("A Microsoft token the validator rejects gets 401 from the sign-in endpoint, so an unproven identity never reaches the handler.")]
    public async Task MicrosoftSignIn_ShouldReturnUnauthorizedForInvalidTokenAsync()
    {
        using HttpClient client = _configuredFactory.CreateAnonymousClient();

        using HttpResponseMessage response = await client.PostAsJsonAsync("/auth/microsoft", new { accessToken = "x" });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test, Description("A Microsoft token the validator rejects gets 401 from the complete endpoint, so no account can be created for an unproven identity.")]
    public async Task CompleteMicrosoftSignUp_ShouldReturnUnauthorizedForInvalidTokenAsync()
    {
        using HttpClient client = _configuredFactory.CreateAnonymousClient();

        using HttpResponseMessage response = await client.PostAsJsonAsync("/auth/microsoft/complete", new { accessToken = "x", username = "alice" });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    #endregion

    #region Helpers

    /// <summary>
    /// Rejects every token, standing in for the real validator so the tests never call Microsoft.
    /// </summary>
    private sealed class RejectingTokenValidator : IMicrosoftAccessTokenValidator
    {
        public Task<string?> ValidateAsync(string accessToken, CancellationToken cancelToken) => Task.FromResult<string?>(null);
    }

    #endregion
}
