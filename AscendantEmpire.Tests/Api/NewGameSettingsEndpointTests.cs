using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

using AscendantEmpire.Application.Options;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace AscendantEmpire.Tests.Api;

/// <summary>
/// Guards <c>GET /games/settings</c>, the bounds and defaults the New Game dialog builds its controls from.
/// </summary>
/// <remarks>
/// <para>
/// Asserted against the raw configuration the host loaded rather than against literals, for two reasons. Repeating the shipped numbers here would only
/// pin them to themselves, and reading the JSON directly is independent of the options binding — so a section member that cannot be written to (a
/// property with no setter, say) shows up as a value the endpoint reports as 0 while the configuration says otherwise, rather than as two matching
/// zeroes.
/// </para>
/// <para>
/// No database: the endpoint reads configuration only, so this sits at the lowest tier <c>docs/testing.md</c> describes.
/// </para>
/// </remarks>
[TestFixture]
public sealed class NewGameSettingsEndpointTests
{
    private ApiTestFactory _factory = null!;

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        _factory = new ApiTestFactory();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _factory.Dispose();
    }

    [Test, Description("Every new-game bound the dialog builds its controls from is reported as configuration spells it, so no section silently reports 0.")]
    public async Task GetGameSettings_ReportsTheConfiguredBounds()
    {
        HttpClient client = _factory.CreateClientWithPermissions();
        IConfiguration configuration = _factory.Services.GetRequiredService<IConfiguration>();

        HttpResponseMessage response = await client.GetAsync("/games/settings");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        JsonNode settings = (await response.Content.ReadFromJsonAsync<JsonNode>())!;
        JsonNode battleMapSettings = settings["battleMapSettings"]!;
        JsonNode technologySettings = settings["technologySettings"]!;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(settings["minimumPlayersPerGame"]!.GetValue<int>(),
                Is.EqualTo(configuration.GetValue<int>("GameSettings:MinimumPlayersPerGame")));
            Assert.That(settings["maximumPlayersPerGame"]!.GetValue<int>(),
                Is.EqualTo(configuration.GetValue<int>("GameSettings:MaximumPlayersPerGame")));

            Assert.That(battleMapSettings["minimumBattleMapSize"]!.GetValue<int>(),
                Is.EqualTo(configuration.GetValue<int>("GameSettings:BattleMapSettings:MinimumBattleMapSize")));
            Assert.That(battleMapSettings["maximumBattleMapSize"]!.GetValue<int>(),
                Is.EqualTo(configuration.GetValue<int>("GameSettings:BattleMapSettings:MaximumBattleMapSize")));
            Assert.That(battleMapSettings["defaultBattleMapSize"]!.GetValue<int>(),
                Is.EqualTo(configuration.GetValue<int>("GameSettings:BattleMapSettings:DefaultBattleMapSize")));
            Assert.That(battleMapSettings["battleMapSizeIncrement"]!.GetValue<int>(),
                Is.EqualTo(configuration.GetValue<int>("GameSettings:BattleMapSettings:BattleMapSizeIncrement")));

            Assert.That(technologySettings["baseResearchPoints"]!.GetValue<int>(),
                Is.EqualTo(configuration.GetValue<int>("GameSettings:TechnologySettings:BaseResearchPoints")));
            Assert.That(technologySettings["technologySpeedMultiplierPercent"]!.GetValue<long>(),
                Is.EqualTo(configuration.GetValue<long>("GameSettings:TechnologySettings:TechnologySpeedMultiplierPercent")));
            Assert.That(technologySettings["technologyFuzzinessPercent"]!.GetValue<long>(),
                Is.EqualTo(configuration.GetValue<long>("GameSettings:TechnologySettings:TechnologyFuzzinessPercent")));
        }
    }

    [Test, Description("The battlefield Sight multiplier is configured, since a missing one binds to 0 and quietly blinds every Unit on a battle map.")]
    public void BattlefieldSightMultiplier_IsConfigured()
    {
        GameSettings settings = _factory.Services.GetRequiredService<IOptions<GameSettings>>().Value;

        Assert.That(settings.BattleMapSettings.BattlefieldSightMultiplier, Is.GreaterThan(0));
    }

    [Test, Description("The default battle map size the dialog opens on is itself a size the save would accept, so the form never starts out invalid.")]
    public async Task GetGameSettings_DefaultBattleMapSize_SitsWithinTheReportedBounds()
    {
        HttpClient client = _factory.CreateClientWithPermissions();

        HttpResponseMessage response = await client.GetAsync("/games/settings");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        JsonNode battleMapSettings = (await response.Content.ReadFromJsonAsync<JsonNode>())!["battleMapSettings"]!;
        int minimum = battleMapSettings["minimumBattleMapSize"]!.GetValue<int>();
        int maximum = battleMapSettings["maximumBattleMapSize"]!.GetValue<int>();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(minimum, Is.LessThan(maximum));
            Assert.That(battleMapSettings["defaultBattleMapSize"]!.GetValue<int>(), Is.InRange(minimum, maximum));
        }
    }

    [Test, Description("The shipped bounds and default all sit on the configured increment, so every notch of the dialog's slider is a size the save accepts.")]
    public async Task GetGameSettings_BattleMapSizeBoundsAndDefault_SitOnTheConfiguredIncrement()
    {
        HttpClient client = _factory.CreateClientWithPermissions();

        HttpResponseMessage response = await client.GetAsync("/games/settings");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        JsonNode battleMapSettings = (await response.Content.ReadFromJsonAsync<JsonNode>())!["battleMapSettings"]!;
        int minimum = battleMapSettings["minimumBattleMapSize"]!.GetValue<int>();
        int maximum = battleMapSettings["maximumBattleMapSize"]!.GetValue<int>();
        int increment = battleMapSettings["battleMapSizeIncrement"]!.GetValue<int>();

        // Asserted before the divisibility checks rather than beside them, since a zero increment would make every one of them throw.
        Assert.That(increment, Is.GreaterThan(0), "a zero increment would wave the save's divisibility check through entirely");

        using (Assert.EnterMultipleScope())
        {
            // The slider steps from the minimum, so the span is what decides whether its top notch is reachable; the two ends and the opening value
            // all have to be multiples for the knob never to sit on a size the save refuses.
            Assert.That((maximum - minimum) % increment, Is.Zero,
                "the slider steps from the minimum, so the maximum must be a whole number of steps away");
            Assert.That(minimum % increment, Is.Zero);
            Assert.That(maximum % increment, Is.Zero);
            Assert.That(battleMapSettings["defaultBattleMapSize"]!.GetValue<int>() % increment, Is.Zero);
        }
    }

    [Test, Description("The player bounds leave a usable range, so the dialog's slider is never a single point or inverted.")]
    public async Task GetGameSettings_PlayerBounds_LeaveAUsableRange()
    {
        HttpClient client = _factory.CreateClientWithPermissions();

        HttpResponseMessage response = await client.GetAsync("/games/settings");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        JsonNode settings = (await response.Content.ReadFromJsonAsync<JsonNode>())!;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(settings["minimumPlayersPerGame"]!.GetValue<int>(), Is.GreaterThan(1));
            Assert.That(settings["maximumPlayersPerGame"]!.GetValue<int>(),
                Is.GreaterThan(settings["minimumPlayersPerGame"]!.GetValue<int>()));
        }
    }

    [Test, Description("The endpoint is behind the fallback policy, so an unauthenticated caller cannot read the server's configuration.")]
    public async Task GetGameSettings_AnonymousCaller_IsRefused()
    {
        HttpClient client = _factory.CreateAnonymousClient();

        HttpResponseMessage response = await client.GetAsync("/games/settings");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}
