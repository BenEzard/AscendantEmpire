using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Settlements.Classes;

namespace AscendantEmpire.Application.Features.Settlements.Services;

/// <summary>
/// Makes a Settlement whose Structure has just been finished a working one: its bank, its storage building, the parent a camp feeds, and its place in the owner's networks.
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
    /// <para>
    /// Each Settlement is given the storage building of its tier, finished and undamaged, unless it already has one. Fails if the catalogue does not hold that building.
    /// </para>
    /// <para>
    /// A builder's cargo fills its own Settlement's bank first. What does not fit goes to the rest of that Settlement's network, and what fits nowhere is lost.
    /// </para>
    /// <para>
    /// A builder's people become a population segment in its own Settlement's bank, added to a segment of the same status, nationality and control Round if there is one.
    /// </para>
    /// <para>
    /// The Player's first completed village is recorded as a <c>PlayerMilestone</c>, which starts their <c>GoldenAge</c>, and they are notified of it.
    /// </para>
    /// </remarks>
    /// <param name="playerId">The Player who owns the Structures, and so the banks.</param>
    /// <param name="builderCargo">What the builders were carrying. Cargo for a Structure that is nobody's Settlement is ignored, since there is no bank to put it in.</param>
    /// <param name="builderPeople">The builders' people, ignored for a Structure that is nobody's Settlement for the same reason.</param>
    /// <returns>A failure leaves the work half saved, so the caller must roll its transaction back.</returns>
    Task<ServiceResultBase> SetUpCompletedSettlementsAsync(
        AscendantEmpireContext context,
        int gameId,
        int playerId,
        IReadOnlyCollection<int> completedStructureInstanceIds,
        IReadOnlyCollection<BuilderCargo> builderCargo,
        IReadOnlyCollection<BuilderPeople> builderPeople,
        CancellationToken cancelToken = default);
}
