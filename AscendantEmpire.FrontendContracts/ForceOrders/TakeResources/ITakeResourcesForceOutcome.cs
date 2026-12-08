namespace AscendantEmpire.FrontendContracts.ForceOrders.TakeResources;

/// <summary>
/// What one Force in a take-resources order actually came away with.
/// </summary>
/// <remarks>
/// The real outcome rather than the plan's. The player drags against a fuzzed estimate of what the tile holds, so a plan can ask for more than is there;
/// each Force is told what reached it and what did not.
/// </remarks>
public interface ITakeResourcesForceOutcome
{
    /// <summary>
    /// The Force. A Force is a category rather than a type, so this is a <c>UnitInstance</c> id today; see <c>docs/Terminology.md</c>.
    /// </summary>
    int UnitInstanceId { get; }

    /// <summary>The Force's name, so the player is told who rather than which id.</summary>
    string DisplayName { get; }

    /// <summary>
    /// Whether this cost the Force its whole turn.
    /// </summary>
    /// <remarks>
    /// True for a Force that ended up with more of something than it started with, whether that came off the tile or out of another Force's hold. Handing
    /// goods over and discarding them are free, so a Force that only gave is left with its movement.
    /// </remarks>
    bool SpentTurn { get; }

    /// <summary>What arrived in the hold, the tile and the other Forces counted together.</summary>
    IReadOnlyCollection<ITakeResourcesAssetLine> Gained { get; }

    /// <summary>What left the hold, whether it went to another Force or was discarded.</summary>
    IReadOnlyCollection<ITakeResourcesAssetLine> GaveAway { get; }

    /// <summary>
    /// What the Force was promised and did not get.
    /// </summary>
    /// <remarks>
    /// The patch held less than the estimate suggested, or an earlier Force in the order had already emptied it. Empty where the plan was met in full,
    /// which is the ordinary case.
    /// </remarks>
    IReadOnlyCollection<ITakeResourcesAssetLine> Shortfall { get; }
}
