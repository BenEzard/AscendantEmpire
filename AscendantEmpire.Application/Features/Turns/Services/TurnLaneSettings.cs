using AscendantEmpire.Domain.Enums.Turns;

namespace AscendantEmpire.Application.Features.Turns.Services;

/// <summary>
/// The fixed facts that tell one kind of turn lane from another.
/// </summary>
/// <param name="TurnDuration">How long a Player has to take their Turn before it is scheduled to end, or null when the lane has no Turn timer.</param>
internal sealed record TurnLaneSettings(
    TimeSpan? TurnDuration,
    TurnPipelineType StartRound,
    TurnPipelineType EndRound,
    TurnPipelineType StartTurn,
    TurnPipelineType EndTurn);
