using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.FoodSimulator.Classes;
using AscendantEmpire.Application.Features.FoodSimulator.Services;
using AscendantEmpire.BackendContracts.FoodSimulator.CompareFoodSimulation;

using Microsoft.EntityFrameworkCore;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.FoodSimulator.Handlers;

public record CompareFoodSimulationRequest(CompareFoodSimulationDto Comparison) : IRequest<ServiceResult<FoodSimulationComparisonResult>>;

/// <summary>
/// Plays a scenario on the game's current values and on a trial's. Nothing is saved.
/// </summary>
/// <remarks>
/// It has no validator: the simulation refuses what it cannot play with an <see cref="ArgumentException"/>, whose message is handed back as it is.
/// </remarks>
internal class CompareFoodSimulationHandler(
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    IFoodSimulationValuesReader valuesReader
) : IRequestHandler<CompareFoodSimulationRequest, ServiceResult<FoodSimulationComparisonResult>>
{
    public async Task<ServiceResult<FoodSimulationComparisonResult>> Handle(CompareFoodSimulationRequest request, CancellationToken cancelToken)
    {
        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        ServiceResult<FoodSimulationValues> values = await valuesReader.GetValuesAsync(context, cancelToken);

        if (values.HasSucceeded == false)
        {
            return ServiceResult<FoodSimulationComparisonResult>.Fail(values.Errors);
        }

        try
        {
            FoodSimulationComparison comparison = FoodSimulation.Compare(
                FoodSimulatorMapper.ToScenario(request.Comparison.Scenario),
                values.SuccessValue!,
                FoodSimulatorMapper.ToTrial(request.Comparison.Trial));

            return ServiceResult<FoodSimulationComparisonResult>.Succeed(FoodSimulatorMapper.ToContract(comparison));
        }
        catch (ArgumentException exception)
        {
            return ServiceResult<FoodSimulationComparisonResult>.Fail(exception.Message);
        }
        catch (OverflowException)
        {
            return ServiceResult<FoodSimulationComparisonResult>.Fail("One of the figures is too large to simulate.");
        }
    }
}
