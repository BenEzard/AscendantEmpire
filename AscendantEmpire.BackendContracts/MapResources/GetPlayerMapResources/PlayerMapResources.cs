namespace AscendantEmpire.BackendContracts.MapResources.GetPlayerMapResources;

/// <summary>
/// Every MapResource the calling Player has discovered, with a quantity for those they can see right now.
/// </summary>
/// <remarks>
/// Fetched for the whole map rather than per tile, so drawing the map is a lookup. Discovery decides what is in here; observation decides only which entries
/// carry a quantity. See "What a discovered MapResource shows" in <c>docs/design/campaign-map/map-resources.md</c>.
/// <para>
/// An entry names its type and its Assets by id and nothing more; what they are called and what to draw for them is in <see cref="Types"/> and
/// <see cref="Assets"/> beside it. A type repeats across every tile that holds it, and a forest's woods across every wooded tile in sight, so naming them
/// per entry would send one map's worth of the catalogue over again.
/// </para>
/// </remarks>
public record PlayerMapResources
{
    /// <summary>
    /// One entry per visible instance, ordered by tile and then slot. A tile holding two carries two entries.
    /// </summary>
    public required IReadOnlyCollection<PlayerMapResourceEntry> Resources { get; init; }

    /// <summary>
    /// Every type named by an entry, once each, ordered by id.
    /// </summary>
    /// <remarks>
    /// Holds exactly the types the entries name and no others, so it cannot disclose a type the Player has discovered nothing of.
    /// </remarks>
    public required IReadOnlyCollection<PlayerMapResourceType> Types { get; init; }

    /// <summary>
    /// Every Asset named by an entry's amounts, once each, ordered by id.
    /// </summary>
    /// <remarks>
    /// Empty where no Distribution is being watched, which is the usual case: only a Distribution on a tile in live sight reports amounts at all.
    /// </remarks>
    public required IReadOnlyCollection<PlayerMapResourceAsset> Assets { get; init; }
}
