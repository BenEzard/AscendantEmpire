using AscendantEmpire.Domain.Enums.Turns;

namespace AscendantEmpire.FrontendContracts.Turns.EndCampaignTurnOrder;

public interface IPossibleAction
{
    public InformationCategory Category { get; }

    /// <summary>
    /// What the action asks of the Player, which decides the group the client lists it under.
    /// </summary>
    public PossibleActionType Type { get; }

    public string Description { get; }

    /// <summary>
    /// A second line to show beneath the description, or null when there is nothing to add.
    /// </summary>
    public string? Detail { get; }

    /// <summary>
    /// Whether the client should mark the action as urgent and list it ahead of the rest of its group.
    /// </summary>
    public bool IsHighPriority { get; }

    /// <summary>
    /// Where on the Campaign Map the action is, when it is somewhere at all.
    /// </summary>
    /// <remarks>
    /// Null for actions that have no place on the map — choosing a research project, renewing a trade deal — so a client offering to pan to an action
    /// can tell the two apart rather than sending the player to tile (0, 0).
    /// </remarks>
    public int? XCoord { get; }

    /// <inheritdoc cref="XCoord"/>
    public int? YCoord { get; }

    public int Id { get; }
    public int RecordTypeId { get; }

    /// <summary>
    /// The template the Force concerned was built from, so a client can draw its map image; null for actions about anything other than a Unit.
    /// </summary>
    public int? UnitTemplateId { get; }

    /// <summary>
    /// The Force's unwounded individuals, for drawing its health bar; null for actions about anything other than a Force.
    /// </summary>
    public int? HealthyCount { get; }

    /// <summary>
    /// The Force's wounded individuals; null for actions about anything other than a Force.
    /// </summary>
    public int? InjuredCount { get; }

    /// <summary>
    /// The strength the Force was raised at, which its health bar is drawn against; null for actions about anything other than a Force.
    /// </summary>
    public int? InitialStrength { get; }
}
