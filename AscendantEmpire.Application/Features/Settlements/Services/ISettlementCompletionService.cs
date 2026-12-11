using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;

namespace AscendantEmpire.Application.Features.Settlements.Services;

/// <summary>
/// Makes a Settlement whose Structure has just been finished a working one: its bank, the parent a camp feeds, and its place in the owner's networks.
/// </summary>
/// <remarks>
/// Done on completion rather than at founding, so a construction site has no <c>AssetBank</c> and nothing that reads banks can credit it, spend from it or feed a Force
/// through it.
/// </remarks>
internal interface ISettlementCompletionService
{
    /// <summary>
    /// Sets up every Settlement standing on the given finished Structures.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Saves, and needs the caller's transaction.</b> The parent resolver and the network recompute read the database, so completion has to be saved before the one and
    /// the designations before the other. The caller's own staged changes are written by the first save.
    /// </para>
    /// <para>
    /// A camp may attach to a village completed in the same call, because all of them are saved before any parent is resolved. A Structure that is nobody's Settlement is
    /// ignored, and a Settlement that already has a bank keeps it.
    /// </para>
    /// </remarks>
    /// <param name="playerId">The Player who owns the Structures, and so the banks.</param>
    /// <returns>A failure leaves the work half saved, so the caller must roll its transaction back.</returns>
    Task<ServiceResultBase> SetUpCompletedSettlementsAsync(
        AscendantEmpireContext context,
        int gameId,
        int playerId,
        IReadOnlyCollection<int> completedStructureInstanceIds,
        CancellationToken cancelToken = default);
}
