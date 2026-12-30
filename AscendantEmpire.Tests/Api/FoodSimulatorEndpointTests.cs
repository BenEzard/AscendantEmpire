using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.FoodSimulator.Classes;
using AscendantEmpire.Application.Features.FoodSimulator.Services;
using AscendantEmpire.Domain.Enums.Authentication;
using AscendantEmpire.Tests.Features.FoodSimulator;

using Microsoft.Extensions.DependencyInjection;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Api;

/// <summary>
/// Guards <c>POST /food-simulator/comparison</c>: that it plays a scenario sent as JSON, and answers one it cannot play with a readable 400.
/// </summary>
/// <remarks>
/// No database, since the reader is replaced by one holding fixed figures. <see cref="EndpointAuthorizationTests"/> covers the permission.
/// </remarks>
[TestFixture]
public sealed class FoodSimulatorEndpointTests
{
    private ApiTestFactory _factory = null!;

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        _factory = new ApiTestFactory
        {
            ConfigureAdditionalTestServices = services => services.AddScoped<IFoodSimulationValuesReader, FixedValuesReader>()
        };
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _factory.Dispose();
    }

    [Test, Description("A scenario and trial sent as the page sends them come back as two runs, with the trial's change in only one of them.")]
    public async Task ShouldReturnBothRunsAsync()
    {
        object trial = new { goldenAgeNewcomersPerRound = 0, takeRateModifiers = new[] { new { fromRound = 2, method = "Gather", flat = 0, percent = 50 } } };

        HttpResponseMessage response = await PostAsync(biome: "Grassland", startingForage: 5_000, trial);
        JsonNode result = (await response.Content.ReadFromJsonAsync<JsonNode>())!;

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result["current"]!["outcome"]!.GetValue<string>(), Is.EqualTo("VillageFinished"));
            Assert.That(SumJoined(result["current"]!), Is.GreaterThan(0));
            Assert.That(SumJoined(result["trial"]!), Is.Zero);
        }
    }

    [Test, Description("The simulation's own message reaches the caller word for word, without the parameter name .NET can add to it.")]
    public async Task ShouldRefuseAScenarioThatCannotBePlayedAsync()
    {
        HttpResponseMessage response = await PostAsync(biome: "Ocean", startingForage: 0, trial: new { });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(await ReadErrorsAsync(response), Is.EqualTo(new[] { "A village must be founded on land." }));
    }

    [Test, Description("A figure too large to scale is the caller's mistake, so it is a 400 with a message rather than a server error.")]
    public async Task ShouldRefuseAFigureTooLargeToSimulateAsync()
    {
        HttpResponseMessage response = await PostAsync(biome: "Grassland", startingForage: long.MaxValue, trial: new { });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(await ReadErrorsAsync(response), Has.Length.EqualTo(1).And.Some.Contains("too large"));
    }

    private async Task<HttpResponseMessage> PostAsync(string biome, long startingForage, object trial)
    {
        using HttpClient client = _factory.CreateClientWithPermissions(PermissionType.EntitySetupTool);

        object scenario = new
        {
            startingTroops = 100,
            startingForage,
            foundingTile = new { biome, geography = "Flat", rivers = new { north = "Medium" } },
            surroundingTiles = Array.Empty<object>(),
            rounds = 10
        };

        return await client.PostAsJsonAsync("/food-simulator/comparison", new { scenario, trial });
    }

    private static int SumJoined(JsonNode run)
    {
        return run["rounds"]!.AsArray().Sum(round => round!["joined"]!.GetValue<int>());
    }

    private static async Task<string[]> ReadErrorsAsync(HttpResponseMessage response)
    {
        JsonNode body = (await response.Content.ReadFromJsonAsync<JsonNode>())!;

        return [.. body["errors"]!.AsArray().Select(error => error!.GetValue<string>())];
    }

    private sealed class FixedValuesReader : IFoodSimulationValuesReader
    {
        Task<ServiceResult<FoodSimulationValues>> IFoodSimulationValuesReader.GetValuesAsync(AscendantEmpireContext context, CancellationToken cancelToken)
        {
            return Task.FromResult(ServiceResult<FoodSimulationValues>.Succeed(FoodSimulationTests.BuildTrialValues()));
        }
    }
}
