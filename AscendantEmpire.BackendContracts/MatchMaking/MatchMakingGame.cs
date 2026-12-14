namespace AscendantEmpire.BackendContracts.MatchMaking;

/// <summary>
/// A joinable game and its player slots, as seen by a specific user during matchmaking.
/// </summary>
/// <remarks>
/// <para>
/// Unlike the anonymous open-games listing, this view includes every active slot — claimed or
/// not — so the matchmaker can show which seats are taken and which are still free.
/// </para>
/// </remarks>
public record MatchMakingGame
{
    public int GameId { get; init; }
    public required string GameName { get; init; }
    public int NumberOfPlayers { get; init; }
    public int MapWidth { get; init; }
    public int MapHeight { get; init; }

    /// <summary>
    /// Whether play has begun, which it does once every slot is claimed and every player has defined themselves.
    /// </summary>
    public bool HasStarted { get; init; }

    /// <summary>
    /// Whether the game is under way and its campaign turn is currently the requesting user's, which is when the client offers Play.
    /// </summary>
    public bool IsYourTurn { get; init; }

    public required IReadOnlyCollection<MatchMakingSlot> Slots { get; init; }
}
