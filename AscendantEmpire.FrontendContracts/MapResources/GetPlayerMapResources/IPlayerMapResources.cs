namespace AscendantEmpire.FrontendContracts.MapResources.GetPlayerMapResources;

/// <summary>
/// Every MapResource on the calling Player's map: live, with a quantity, where they can see right now, and as they last saw it everywhere else.
/// </summary>
/// <remarks>
/// <para>
/// Fetched once for the whole map, so drawing a tile is a lookup rather than a request per tile.
/// </para>
/// <para>
/// A resource the Player has not discovered is never included, and neither is one on ground they have never explored — an unexplored tile discloses nothing
/// at all. An exhausted one is left out of a tile in sight. A tile out of sight carries what the Player last saw there, without a quantity, whatever has
/// happened since, so it does not leak what other Players have been doing. <c>IsObserved</c> says which it is.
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
