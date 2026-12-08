using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Classes;

namespace AscendantEmpire.Application.Features.Assets.Services;

/// <summary>
/// Reads what each named Force is carrying, stack by stack.
/// </summary>
/// <remarks>
/// Beside <see cref="IForceCarryingCapacityReader"/>, which answers how much weight a hold is under rather than what is in it. One query whatever the size
/// of the selection, and nothing but a Force's own cargo bank: a Force standing in a Settlement does not report its storehouse.
/// </remarks>
internal interface IForceCargoReader
{
    /// <summary>
    /// What each Force named holds, keyed by Force id and in ascending Asset id.
    /// </summary>
    /// <param name="forceIds">The Forces to read. A Force carrying nothing is absent rather than present with an empty list.</param>
    Task<IReadOnlyDictionary<int, IReadOnlyCollection<ForceCargoStack>>> GetForForcesAsync(
        AscendantEmpireContext context,
        IReadOnlyCollection<int> forceIds,
        CancellationToken cancelToken = default);
}
