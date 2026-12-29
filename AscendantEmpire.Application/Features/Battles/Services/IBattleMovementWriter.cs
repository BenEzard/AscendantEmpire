using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;
using AscendantEmpire.Domain.Entities.Battles;

namespace AscendantEmpire.Application.Features.Battles.Services;

/// <summary>
/// The single writer of <see cref="BattleMovementHistory"/>: it steps a group on a battle map and records the step with it.
/// </summary>
internal interface IBattleMovementWriter
{
    /// <summary>
    /// Stages a group's new tile, a history row for each of its Units and one row for each witness, for the caller's save to commit together.
    /// </summary>
    /// <remarks>
    /// Stages nothing when it refuses. The rows of one step share one sequence number.
    /// </remarks>
    /// <param name="units">Everything that steps, tracked by the context and loaded with its Unit.</param>
    /// <param name="playerTurnId">The open Turn in the Battle's own lane.</param>
    Task<ServiceResultBase> StepAsync(
        AscendantEmpireContext context,
        IReadOnlyCollection<BattleUnit> units,
        int destinationTileId,
        int playerTurnId,
        IReadOnlyCollection<BattleStepWitness> witnesses,
        CancellationToken cancelToken = default);
}
