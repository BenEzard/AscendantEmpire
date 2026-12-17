using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Domain.Entities.Games;

namespace AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;

/// <summary>
/// The one read path for which enemy Forces a Player has spotted.
/// </summary>
/// <remarks>
/// Everything that shows or reports another Player's Force asks here first, so a Force nobody has spotted can only leak through a reader that skipped it.
/// </remarks>
internal interface ISpottedForceReader
{
    /// <summary>
    /// The Forces the Player has spotted, as Units in no Command and as Commands.
    /// </summary>
    Task<IReadOnlySet<ForceKey>> GetSpottedAsync(AscendantEmpireContext context, int gameId, int playerId, CancellationToken cancelToken = default);

    /// <summary>
    /// Which of the given Units the Player has spotted, each through its own Force, so every member of a spotted Command counts.
    /// </summary>
    Task<IReadOnlySet<int>> GetSpottedUnitIdsAsync(AscendantEmpireContext context, int gameId, int playerId, IReadOnlyCollection<int> unitInstanceIds, CancellationToken cancelToken = default);

    /// <summary>
    /// The spotted rows of the given Players for the given Forces, with their stamps, for callers that need to know when as well as whether.
    /// </summary>
    Task<IReadOnlyCollection<PlayerSpottedForce>> GetSpottedRowsAsync(
        AscendantEmpireContext context,
        int gameId,
        IReadOnlyCollection<int> playerIds,
        IReadOnlyCollection<ForceKey> forces,
        CancellationToken cancelToken = default);
}
