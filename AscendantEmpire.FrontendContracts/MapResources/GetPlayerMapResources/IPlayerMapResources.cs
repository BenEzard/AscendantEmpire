namespace AscendantEmpire.FrontendContracts.MapResources.GetPlayerMapResources;

/// <summary>
/// Every MapResource the calling Player has discovered, with a quantity for those they can see right now.
/// </summary>
/// <remarks>
/// <para>
/// Fetched once for the whole map, so drawing a tile is a lookup rather than a request per tile.
/// </para>
/// <para>
/// A resource the Player has not discovered is never included, and neither is one on ground they have never explored — an unexplored tile discloses nothing
/// at all. One they have found on ground they have been to stays included wherever they go, because what they found is a fact about the map they have learned
/// — but it carries a quantity only while the tile is observed, since a quantity changes as it is extracted and would otherwise leak what other Players have
/// been doing there. <c>IsObserved</c> says which it is.
/// </para>
/// <para>
/// An entry names its type and its Assets by id alone; their names and icons are in <c>Types</c> and <c>Assets</c> beside it. A type repeats across every
/// tile that holds it, so naming it per entry would send one map's worth of the catalogue over again.
/// </para>
/// </remarks>
public interface IPlayerMapResources
{
    /// <summary>
    /// One entry per visible instance, ordered by tile and then slot.
    /// </summary>
    IReadOnlyCollection<IPlayerMapResourceEntry> Resources { get; }

    /// <summary>
    /// Every type named by an entry, once each, ordered by id. Holds exactly the types the entries name and no others.
    /// </summary>
    IReadOnlyCollection<IPlayerMapResourceType> Types { get; }

    /// <summary>
    /// Every Asset named by an entry's amounts, once each, ordered by id. Empty where no Distribution is being watched.
    /// </summary>
    IReadOnlyCollection<IPlayerMapResourceAsset> Assets { get; }
}
