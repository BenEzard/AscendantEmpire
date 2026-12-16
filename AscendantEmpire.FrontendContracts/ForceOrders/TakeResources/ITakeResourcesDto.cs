namespace AscendantEmpire.FrontendContracts.ForceOrders.TakeResources;

/// <summary>
/// The body of a take-resources order: what each Force in the selection should end up carrying.
/// </summary>
/// <remarks>
/// <para>
/// The game and player are deliberately absent - they come from the caller's game token, so an order cannot be aimed at another player's Forces. The tile is
/// absent for the same reason a split carries none: the resources are taken where the Forces already stand, and naming a tile would let a caller take from
/// one their Forces are nowhere near. Nor is any MapResource named: the plan is written in Assets, and which instance each unit is charged against is the
/// server's to decide.
/// </para>
/// <para>
/// <b>A destination, not a list of movements.</b> The dialog works in final state - this Force finishes holding that - so the order says the same, and the
/// server works out the rest: a Force holding less than it did funds the Forces holding more, whatever is still wanted comes off the tile, and anything left
/// over is dropped on the tile. Sending the movements instead would make the client decide who hands to whom, which is a decision it has no reason to own and the
/// server would have to re-derive anyway in order to divide a patch that turned out short.
/// </para>
/// </remarks>
public interface ITakeResourcesDto
{
    /// <summary>
    /// A plan per Force. Every one must exist, still be standing, belong to the caller and be on one tile with the rest.
    /// </summary>
    /// <remarks>
    /// A Force the selection holds but the plan leaves out is not in the order at all, and nothing happens to it. A Force named twice is a caller error
    /// rather than two plans, and the order is refused.
    /// </remarks>
    IReadOnlyCollection<ITakeResourcesForcePlan> Forces { get; }
}
