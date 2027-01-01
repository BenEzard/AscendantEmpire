using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.BackendContracts.CampaignMaps;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;

/// <summary>
/// One step of a Force, as the spotting rolls need it.
/// </summary>
/// <param name="TurnSequence">The move's own sequence, so a Force spotted on arrival counts as seen at the step that brought it.</param>
internal sealed record SpottingStep(int GameId, int ActingPlayerId, int PlayerTurnId, int RoundNumber, int TurnSequence, int MovedCommandId, Coord Destination);

/// <summary>
/// Keeps <c>PlayerSpottedForce</c> true: rolls for enemy Forces in each coalition's Sight, and clears those that have left it.
/// </summary>
/// <remarks>
/// <para>
/// A Force not yet spotted by a coalition is rolled for once at the start of every Round while in its Sight, and once more whenever a step brings it into
/// that Sight, or brings a coalition's Sight onto it. A success writes a row for every member. A Force one member has spotted is spotted by all of them,
/// so a member missing the row is given a copy with the earliest stamp rather than rolled for.
/// </para>
/// <para>
/// No method saves: the caller owns the unit of work, so the rows go in with whatever else the Round, step or split writes.
/// </para>
/// </remarks>
internal interface ISpottingService
{
    /// <summary>
    /// The start-of-Round pass: clears every Force that has left a coalition's Sight, then rolls for every enemy Force in it not yet spotted.
    /// </summary>
    /// <returns>Every coalition's fields of view, for the passes that share them.</returns>
    Task<ServiceResult<IReadOnlyCollection<ObserverFieldOfView>>> ReconcileRoundAsync(AscendantEmpireContext context, int gameId, int roundNumber, CancellationToken cancelToken = default);

    /// <summary>
    /// The rolls a step makes: every other coalition that can now see the moved Force, and the acting coalition for every enemy Force now in its Sight.
    /// </summary>
    /// <remarks>
    /// Called before the step is saved, so the moved Units' own Observers are placed at <see cref="SpottingStep.Destination"/> rather than where the
    /// database still has them.
    /// </remarks>
    /// <returns>The acting coalition's fields of view, for the passes that share them, or none where the acting Player is in no coalition.</returns>
    Task<ServiceResult<IReadOnlyCollection<ObserverFieldOfView>>> RollOnStepAsync(AscendantEmpireContext context, SpottingStep step, CancellationToken cancelToken = default);

    /// <summary>
    /// Gives every Force a split left behind the original's spotting, with the same stamp and answer, so splitting never hides a Force.
    /// </summary>
    /// <param name="originalCommandId">The Force as it was before the split. It may be among <paramref name="resultingCommandIds"/>, and keeps the rows it has.</param>
    Task CopySpottingAsync(
        AscendantEmpireContext context,
        int gameId,
        int originalCommandId,
        IReadOnlyCollection<int> resultingCommandIds,
        CancellationToken cancelToken = default);
}
