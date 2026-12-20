namespace AscendantEmpire.FrontendContracts.ForceOrders.MakeContact;

/// <summary>
/// The body of an order to introduce the caller to the peoples near the given Forces.
/// </summary>
/// <remarks>
/// Who is met is never named: the server works out who is in reach, and the client could not tell one unknown people from another. The game and player come from the caller's game token.
/// </remarks>
public interface IMakeContactDto
{
    /// <summary>
    /// The Forces making contact, all on one tile. <c>UnitInstance</c> ids today; see <c>docs/Terminology.md</c>.
    /// </summary>
    IReadOnlyCollection<int> UnitInstanceIds { get; }

    /// <summary>
    /// Whether to meet only the peoples with a spotted Force on the same tile, as the encounter dialog does, rather than everybody in reach.
    /// </summary>
    bool OnlyOnSharedTile { get; }
}
