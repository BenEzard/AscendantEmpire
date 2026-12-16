namespace AscendantEmpire.FrontendContracts.ForceOrders.TakeResources;

/// <summary>
/// One Asset lying on the tile, pooled across the dropped pile of it and every MapResource there that yields it.
/// </summary>
/// <remarks>
/// <para>
/// Pooled rather than listed per source because the dialog moves Assets, not patches: a pile and two berry patches on one tile are one stock of berries to
/// the player, and what each unit is charged against is the server's business. The pile is drawn down first.
/// </para>
/// <para>
/// A MapResource yields several Assets at once at its own rates, and taking one of them is charged against the instance on its own - so carrying off the
/// berries lowers what is left of everything else that patch would have given.
/// </para>
/// </remarks>
public interface ITakeResourcesTileAsset : ITakeResourcesAssetStack
{
    /// <summary>
    /// Whether <see cref="ITakeResourcesAssetStack.Quantity"/> is this Player's own fuzzed figure rather than what is really there.
    /// </summary>
    /// <remarks>
    /// The true quantity never leaves the server, so a plan built on an estimate may ask for more than the patch holds. The order then takes what is
    /// actually there and reports the shortfall per Force. False when nothing estimated contributed: a pile is exact, and so is a MapResource whose type was
    /// authored with no fuzzy range.
    /// </remarks>
    bool IsEstimate { get; }
}
