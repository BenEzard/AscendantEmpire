using AscendantEmpire.Api.Utilities;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Features.FoodSimulator.Handlers;
using AscendantEmpire.BackendContracts.FoodSimulator.CompareFoodSimulation;
using AscendantEmpire.BackendContracts.FoodSimulator.GetFoodSimulatorValues;
using AscendantEmpire.Domain.Enums.Authentication;
using AscendantEmpire.FrontendContracts;
using AscendantEmpire.FrontendContracts.FoodSimulator.CompareFoodSimulation;
using AscendantEmpire.FrontendContracts.FoodSimulator.GetFoodSimulatorValues;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Api.Controllers;

/// <summary>
/// The Food Resource Simulator in the Entity Setup Tool. Every endpoint only reads. See <c>docs/design/food-simulator.md</c>.
/// </summary>
[ApiController]
[Route("[controller]")]
[Authorize(Policy = nameof(PermissionType.EntitySetupTool))]
public class FoodSimulatorController : ControllerBase
{
    /// <summary>
    /// Get the figures the game plays with now, the technologies a scenario can schedule and the most Rounds it can run for
    /// </summary>
    /// <response code="200">The current figures</response>
    /// <response code="400">The catalogue is incomplete, naming everything missing from it</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpGet("values")]
    [ProducesResponseType(typeof(IFoodSimulatorValues), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> GetFoodSimulatorValuesAsync([FromServices] IMediator mediator, CancellationToken cancelToken)
    {
        ServiceResult<FoodSimulatorValues> response = await mediator.Send(new GetFoodSimulatorValuesRequest(), cancelToken);

        return response.ToActionResult();
    }

    /// <summary>
    /// Play a scenario on the game's current values and on a trial's, and return both results
    /// </summary>
    /// <remarks>
    /// A POST only because the scenario is too large for a query string. Nothing is saved.
    /// </remarks>
    /// <response code="200">Both results</response>
    /// <response code="400">The scenario or the trial cannot be played, or the catalogue is incomplete</response>
    /// <response code="500">Returns an error response with an array of errors in the event of an exception or other server error</response>
    [HttpPost("comparison")]
    [ProducesResponseType(typeof(IFoodSimulationComparisonResult), 200)]
    [ProducesResponseType(typeof(IApiErrorResult), 400)]
    [ProducesResponseType(typeof(IApiErrorResult), 500)]
    public async Task<IActionResult> CompareFoodSimulationAsync(
        [FromServices] IMediator mediator,
        [FromBody] CompareFoodSimulationDto comparison,
        CancellationToken cancelToken)
    {
        ServiceResult<FoodSimulationComparisonResult> response = await mediator.Send(new CompareFoodSimulationRequest(comparison), cancelToken);

        return response.ToActionResult();
    }
}
