namespace AscendantEmpire.FrontendContracts.ForceOrders.TakeResources;

/// <summary>
/// What one Force should be carrying once the order is done.
/// </summary>
public interface ITakeResourcesForcePlan
{
    /// <summary>The Force. A <c>UnitInstance</c> id today; see <c>docs/Terminology.md</c>.</summary>
    int UnitInstanceId { get; }

    /// <summary>
    /// The hold as the player left it, a line per Asset.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The whole hold, not the change to it. An Asset the Force is carrying and this list omits is a line of zero, which is to say the player emptied it.
    /// </para>
    /// <para>
    /// Weighed against the Force's Carrying Capacity before anything is written, so a plan that would overload a hold is refused whole rather than clamped -
    /// the dialog priced every drag against the same figure, so an overweight plan is a stale dialog rather than an ordinary outcome.
    /// </para>
    /// </remarks>
    IReadOnlyCollection<ITakeResourcesPlannedAsset> Carrying { get; }
}

/// <summary>
/// One Asset in a Force's plan, and how much of it the Force should finish holding.
/// </summary>
public interface ITakeResourcesPlannedAsset
{
    int AssetId { get; }

    /// <summary>Whole units. Negative is refused; a part unit is not something a Force can carry.</summary>
    int Quantity { get; }
}
