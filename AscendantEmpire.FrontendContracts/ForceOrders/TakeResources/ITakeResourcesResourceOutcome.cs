namespace AscendantEmpire.FrontendContracts.ForceOrders.TakeResources;

/// <summary>
/// One MapResource the order charged, and what it cost it.
/// </summary>
/// <remarks>
/// A plan written in Assets can draw on both of a tile's MapResources at once - two patches yielding berries are one pile to the player - so the result
/// names each instance it charged rather than assuming there was only one.
/// </remarks>
public interface ITakeResourcesResourceOutcome
{
    int MapResourceInstanceId { get; }

    /// <summary>The MapResourceType's name, e.g. Berries.</summary>
    string DisplayName { get; }

    /// <summary>
    /// How many whole units came off the instance, rounded up.
    /// </summary>
    /// <remarks>
    /// Units of the MapResource, not of any Asset. A unit yields its type's rate of each Asset it gives, and taking one of those Assets is charged against
    /// the instance on its own, so the units here are generally more than the Asset lines alone would suggest. Rounded up because a yield that gives more
    /// than one Asset per unit charges a fraction of one, and a patch that visibly shrank must not be reported as untouched.
    /// </remarks>
    int UnitsTaken { get; }

    /// <summary>
    /// Whether the instance is now empty.
    /// </summary>
    /// <remarks>
    /// A renewable one is not gone: it goes dormant and may come back at the end of a round. Reported because the player has just emptied it themselves, so
    /// it discloses nothing they do not already know.
    /// </remarks>
    bool IsExhausted { get; }
}
