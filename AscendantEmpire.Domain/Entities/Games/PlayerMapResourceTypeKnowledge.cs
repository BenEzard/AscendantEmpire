namespace AscendantEmpire.Domain.Entities.Games;

/// <summary>
/// What a Player knows of one MapResourceType as a whole: when they first saw one, and when they researched it. Keyed on the Player and the type.
/// </summary>
/// <remarks>
/// <para>
/// Research comes from discovering a technology that grants the type (<c>IPlayerMapResourceResearchService</c>). It is what lets the Player extract a type that
/// <c>RequiresResearchToExtract</c>, or feed from it. See "Research first" in <c>docs/design/campaign-map/map-resources.md</c>.
/// </para>
/// <para>
/// A type can be researched before it is ever seen, so either Round can be set without the other. No row means neither has happened.
/// </para>
/// </remarks>
public class PlayerMapResourceTypeKnowledge
{
    public int PlayerId { get; set; }

    /// <summary>
    /// The type known about (a <c>map.MapResourceType</c>).
    /// </summary>
    public int MapResourceTypeId { get; set; }

    /// <summary>
    /// The Game the Player belongs to, carried so the game delete can purge these rows directly.
    /// </summary>
    public int GameId { get; set; }

    /// <summary>
    /// The Round the Player first saw an instance of the type, or <see langword="null"/> while they have researched it but not yet seen one.
    /// </summary>
    public int? FirstSeenOnRound { get; set; }

    /// <summary>
    /// The Round the Player finished researching the type, or <see langword="null"/> while they have not.
    /// </summary>
    public int? ResearchedOnRound { get; set; }
}
