namespace AscendantEmpire.FrontendContracts.ForceOrders.TakeResources;

/// <summary>
/// What a take-resources order produced: what each Force is now carrying, what it cost the tile, and what was thrown away.
/// </summary>
/// <remarks>
/// <para>
/// No map payload, matching <c>ISettleForceResult</c> and <c>ISplitForceResult</c>. The order lowers MapResource quantities and spends the Forces' movement,
/// and the client refetches its view rather than being handed a patch to merge - which is also how the tile's estimates and its food figure come back right.
/// </para>
/// <para>
/// Picking up or receiving costs the whole turn, so every Force that ended up with more than it started with comes back with no movement remaining.
/// </para>
/// </remarks>
public interface ITakeResourcesResult
{
    /// <summary>The tile it happened on.</summary>
    int XCoord { get; }

    /// <summary>The tile it happened on.</summary>
    int YCoord { get; }

    /// <summary>What each Force in the order came away with, in ascending Force id - which is also the order a short patch was divided in.</summary>
    IReadOnlyCollection<ITakeResourcesForceOutcome> Forces { get; }

    /// <summary>Every MapResource the order charged, in tile slot order. Empty where the plan only moved goods between Forces.</summary>
    IReadOnlyCollection<ITakeResourcesResourceOutcome> Resources { get; }

    /// <summary>
    /// What left the selection's holds, went to no other Force, and now lies loose on the tile for anyone to pick up.
    /// </summary>
    /// <remarks>Whole units: the fraction of a unit a pile cannot hold is discarded and reported nowhere.</remarks>
    IReadOnlyCollection<ITakeResourcesAssetLine> Dropped { get; }

    /// <summary>
    /// What was dropped in the player's own Settlement's territory and went into its network's banks instead of onto the ground.
    /// </summary>
    IReadOnlyCollection<ITakeResourcesAssetLine> Banked { get; }

    /// <summary>
    /// What was dropped beside a MapResource that yields only that Asset, and went back into it.
    /// </summary>
    IReadOnlyCollection<ITakeResourcesAssetLine> Returned { get; }
}
