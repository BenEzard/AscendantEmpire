using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Classes;

namespace AscendantEmpire.Application.Features.Assets.Services;

/// <summary>
/// Reads what each named Force can carry and what it is already carrying.
/// </summary>
/// <remarks>
/// <para>
/// One query, whatever the size of the selection, and scalars only - which is what lets <c>ForceActionContextBuilder</c> read it without leaving the lighter
/// test tier.
/// </para>
/// <para>
/// The one place a budget is assembled: the button, the dialog's promise and the write all come through here, so none of them can disagree about what a
/// Force can take. The Player's modifiers are applied on the way out.
/// </para>
/// </remarks>
internal interface IForceCarryingCapacityReader
{
    /// <summary>
    /// The capacity and load of each Force named, keyed by Force id.
    /// </summary>
    /// <param name="forceIds">The Forces to read. A Force with no compiled snapshot is left out rather than reported as carrying nothing.</param>
    Task<IReadOnlyDictionary<int, ForceCarryingCapacity>> GetForForcesAsync(
        AscendantEmpireContext context,
        IReadOnlyCollection<int> forceIds,
        CancellationToken cancelToken = default);
}
