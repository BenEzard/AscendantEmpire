namespace AscendantEmpire.Application.Features.Turns.Services.EndCampaignTurnPossibleActions;

/// <summary>
/// Finds the Player's Forces on the Campaign Map that need no orders this Turn, because they already have some or are recovering from movement debt.
/// </summary>
/// <remarks>
/// Deliberately not an <see cref="IPossibleActionCheck"/>: anything a check returns stops the Turn from ending until the Player confirms it, and these Forces ask nothing of them.
/// </remarks>
internal interface IForcesWithOrdersReader
{
    Task<IReadOnlyList<PossibleAction>> GetForcesWithOrdersAsync(int gameId, int playerId, CancellationToken cancelToken);
}
