using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Units;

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

    /// <summary>
    /// The enemy Units that would defend a tile if the Player attacked it, tracked by the context and ordered by id. Empty when the Player has spotted none of them.
    /// </summary>
    /// <remarks>
    /// <para>
    /// One spotted enemy is what allows an attack, and every enemy on the tile then defends, hidden ones included; see "Spotting and battle" in <c>docs/design/campaign-map/vision.md</c>.
    /// Spotting by an ally is copied onto the Player's own rows, so asking for the Player alone covers the coalition. A Unit in a spotted Command is spotted through it. A wiped-out Unit is left
    /// out, as is one already on a battle map, which must not be placed twice.
    /// </para>
    /// <para>
    /// Tracked because each Unit's starting battle tile is written onto it, and ordered so the Battle that results is the same however the database happened to return the rows.
    /// </para>
    /// </remarks>
    Task<IReadOnlyCollection<UnitInstance>> GetDefendersOnTileAsync(
        AscendantEmpireContext context,
        int gameId,
        int playerId,
        int campaignMapTileId,
        CancellationToken cancelToken = default);
}
