using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.FoodSimulator.Classes;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.FoodSimulator.Services;

/// <summary>
/// Reads the catalogue figures a <see cref="FoodSimulation"/> runs on.
/// </summary>
/// <remarks>
/// From the live catalogue rather than the seed classes, so a simulation reflects values edited in the Entity Setup Tool.
/// </remarks>
internal interface IFoodSimulationValuesReader
{
    /// <returns>The figures, or every part of the catalogue that has to be seeded first.</returns>
    Task<ServiceResult<FoodSimulationValues>> GetValuesAsync(AscendantEmpireContext context, CancellationToken cancelToken = default);
}
