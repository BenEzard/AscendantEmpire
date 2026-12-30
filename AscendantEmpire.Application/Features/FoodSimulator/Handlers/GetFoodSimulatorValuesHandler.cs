using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.FoodSimulator.Classes;
using AscendantEmpire.Application.Features.FoodSimulator.Services;
using AscendantEmpire.BackendContracts.FoodSimulator.GetFoodSimulatorValues;

using Microsoft.EntityFrameworkCore;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.FoodSimulator.Handlers;

public record GetFoodSimulatorValuesRequest() : IRequest<ServiceResult<FoodSimulatorValues>>;

/// <summary>
/// Reads the figures the game plays with now, for the Food Resource Simulator to start each trial value at.
/// </summary>
internal class GetFoodSimulatorValuesHandler(
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    IFoodSimulationValuesReader valuesReader
) : IRequestHandler<GetFoodSimulatorValuesRequest, ServiceResult<FoodSimulatorValues>>
{
    public async Task<ServiceResult<FoodSimulatorValues>> Handle(GetFoodSimulatorValuesRequest request, CancellationToken cancelToken)
    {
        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        ServiceResult<FoodSimulationValues> values = await valuesReader.GetValuesAsync(context, cancelToken);

        return values.HasSucceeded
            ? ServiceResult<FoodSimulatorValues>.Succeed(FoodSimulatorMapper.ToContract(values.SuccessValue!))
            : ServiceResult<FoodSimulatorValues>.Fail(values.Errors);
    }
}
