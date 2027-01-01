using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;

namespace AscendantEmpire.Application.Features.Maps.MapResources.Services;

/// <summary>
/// Finds MapResources for Players on the tiles their own Observers see and their own Settlements work.
/// </summary>
/// <remarks>
/// <para>
/// Runs on the fields of view the spotting pass has just worked out, so both agree on who sees what. A coalition's shared Sight finds nothing: each Observer
/// searches for its owner alone. The chances are <c>MapResourceDiscoveryRules</c>.
/// </para>
/// <para>
/// Neither method saves: the caller owns the unit of work. Both are safe to repeat, since every draw is seeded and a find is never made twice.
/// </para>
/// </remarks>
internal interface IPlayerMapResourceDiscoveryService
{
    /// <summary>
    /// The start-of-Round pass, for every Player, over every tile they see or work.
    /// </summary>
    /// <param name="views">Every Player's fields of view.</param>
    Task DiscoverForRoundAsync(
        AscendantEmpireContext context,
        int gameId,
        int roundNumber,
        IReadOnlyCollection<ObserverFieldOfView> views,
        CancellationToken cancelToken = default);

    /// <summary>
    /// The pass a step makes, for the moving Player, over the tiles the moved Units now see.
    /// </summary>
    /// <remarks>
    /// Every Observer and Settlement of the Player's still counts towards the search of those tiles, not only the Units that moved.
    /// </remarks>
    /// <param name="views">The moving Player's fields of view, with the moved Units at their destination.</param>
    Task DiscoverOnStepAsync(
        AscendantEmpireContext context,
        int gameId,
        int playerId,
        int roundNumber,
        IReadOnlyCollection<int> movedUnitIds,
        IReadOnlyCollection<ObserverFieldOfView> views,
        CancellationToken cancelToken = default);
}
