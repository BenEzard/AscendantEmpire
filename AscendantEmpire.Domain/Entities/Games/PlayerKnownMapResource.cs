namespace AscendantEmpire.Domain.Entities.Games;

/// <summary>
/// A MapResource instance a Player has discovered.
/// </summary>
/// <remarks>
/// <para>
/// Discovered is not the same as seen, and the two decide different things. A row here means the Player recognises the MapResource whenever they see its tile. What their map
/// shows once they look away is what they last saw there, in <see cref="PlayerSeenMapResource"/>. See "What a discovered MapResource shows" in
/// <c>docs/design/campaign-map/map-resources.md</c>.
/// </para>
/// <para>
/// Written by <c>IPlayerMapResourceDiscoveryService</c>, and deleted with the instance when it is gone for good. An instance created by spread starts discovered by
/// nobody. A row is kept while the type is locked for the Player, though nothing shows it.
/// </para>
/// <para>
/// No navigation properties, the same as <see cref="PlayerKnownStructure"/>.
/// </para>
/// </remarks>
public class PlayerKnownMapResource
{
    public int Id { get; set; }

    /// <summary>
    /// The Game, carried so the game delete can purge these rows directly.
    /// </summary>
    public int GameId { get; set; }

    /// <summary>
    /// The Player who discovered the instance.
    /// </summary>
    public int PlayerId { get; set; }

    /// <summary>
    /// The instance discovered.
    /// </summary>
    public int MapResourceInstanceId { get; set; }

    /// <summary>
    /// The Round the Player discovered it.
    /// </summary>
    public int DiscoveredOnRound { get; set; }

    /// <summary>
    /// The deepest layer of a stratified instance the Player has surveyed, or <see langword="null"/> for any other kind.
    /// </summary>
    /// <remarks>
    /// Every layer down to this one is known: one found through a deeper layer has empty layers above it. A survey can reveal that a layer is empty, and that still counts.
    /// </remarks>
    public int? DeepestLayerSurveyed { get; set; }
}
