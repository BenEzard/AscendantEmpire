using AscendantEmpire.Application.Data;

namespace AscendantEmpire.Application.Features.Turns.Services.EndCampaignTurnPossibleActions;

/// <summary>
/// Finds the Player's Forces that the end of this Turn will wipe out unless the Player acts.
/// </summary>
/// <remarks>
/// <para>
/// Today that is starvation only: a Force with every individual already wounded, standing where its tile's support forecast says it will not be fully fed. A wound with
/// nobody healthy left to take it is a death (see <c>StarvationCasualtyCalculator.Apply</c>), so any hunger at all finishes such a Force.
/// </para>
/// <para>
/// The forecast does not count food the Force carries, which <c>Gathering</c> eats as a last meal, so a Force with a full load may be reported in peril when it would
/// survive. Warning too often is the safe side of that.
/// </para>
/// </remarks>
internal interface IForcePerilReader
{
    /// <summary>
    /// The ids of the Player's Forces in peril.
    /// </summary>
    /// <param name="context">The caller's context, read through and never written to.</param>
    Task<IReadOnlySet<int>> GetForcesInPerilAsync(AscendantEmpireContext context, int gameId, int playerId, CancellationToken cancelToken = default);
}
