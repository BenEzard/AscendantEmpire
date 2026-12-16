namespace AscendantEmpire.FrontendContracts.ForceOrders.TakeResources;

/// <summary>
/// What the take-resources dialog opens with: everything the selection could pick up where it stands, and every Force it could be loaded into.
/// </summary>
/// <remarks>
/// <para>
/// Fetched when the dialog opens rather than carried on the context-actions list endpoint, for the same reason the split options are: that endpoint says
/// only whether an action is available, and a per-action payload on it would make every action's contract the union of every action's needs. See
/// <c>docs/design/units/force-context-action-toolbar.md</c>, "Splitting needs parameters".
/// </para>
/// <para>
/// The tile is not named. The dialog opens over a selection that is already standing somewhere, so coordinates would only be a second place for the client
/// and the server to disagree about where that is.
/// </para>
/// </remarks>
public interface ITakeResourcesOptions
{
    /// <summary>
    /// What is lying on the tile, pooled per Asset and in Asset id order.
    /// </summary>
    /// <remarks>
    /// Empty where nothing is takeable - which the toolbar would already have hidden the button for, so a dialog seeing it has been opened against a tile
    /// that changed under it. A MapResource holding its amount in child rows contributes nothing: a Distribution and a stratified instance have no quantity
    /// to take against, and neither is takeable yet.
    /// </remarks>
    IReadOnlyCollection<ITakeResourcesTileAsset> TileAssets { get; }

    /// <summary>The selected Forces, in ascending Force id - which is also the order a short patch is divided in.</summary>
    IReadOnlyCollection<ITakeResourcesForceState> Forces { get; }

    /// <summary>Whether what the selection drops here goes into the player's own Settlement's store before the ground, which the dialog labels Deposit.</summary>
    bool DropsIntoSettlement { get; }
}
