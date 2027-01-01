using AscendantEmpire.Domain.Entities.Games;

using System.ComponentModel.DataAnnotations;

namespace AscendantEmpire.Domain.Entities.Units;

/// <summary>
/// One or more <see cref="UnitInstance"/>s operating under a shared command structure on a single campaign tile.
/// </summary>
/// <remarks>
/// <para>
/// The military concept, <b>not</b> a CQRS command. Nothing in this solution uses "Command" for a write request — requests are named
/// <c>*Request</c> and handled by <c>*Handler</c> — so the name is free, but it is worth saying once.
/// </para>
/// <para>
/// A Command is a <b>Force</b>: what occupies a tile and moves as one. Every <see cref="UnitInstance"/> is in exactly one, so a Unit by itself is a
/// Command of one. See <c>docs/Terminology.md</c>.
/// </para>
/// <para>
/// A Command may have no commander, so being in one costs no officer. A Command of only Unled Units never has one.
/// </para>
/// <para>
/// <b>The commanding officer is deliberately absent.</b> The design gives a Command one Command Commander whose rank sets its maximum total
/// strength, maximum number of Units and maximum attached Specialists — but neither <c>Officer</c> nor <c>Specialist</c> exists as an entity yet
/// (<c>PlayerOfficerRank</c> is per-player rank <i>configuration</i>, not a person), so there is nothing to reference and none of those limits are
/// enforced anywhere. When officers are modelled this entity gains an officer reference and the limits derive from that officer's rank. Adding a
/// bare rank column now would invent a shape the real relationship may not want. See
/// <c>docs/design/units/military-organisation-implementation-notes.md</c>, which parks the officer economy explicitly.
/// </para>
/// </remarks>
public class Command
{
    public const int NAME_MAX_LENGTH = 100;

    public int Id { get; set; }

    public int GameId { get; set; }

    /// <summary>
    /// The player who owns this Command. Named for ownership rather than command, consistently with the rest of the model.
    /// </summary>
    public int OwnerPlayerId { get; set; }

    public int CampaignMapTileId { get; set; }

    /// <summary>
    /// Never set: where a Command stands on a battle map is in <c>BattleUnit.BattleMapTileId</c>, one for each of its groups.
    /// </summary>
    public int? BattleMapTileId { get; set; }

    /// <summary>
    /// The player's own name for this Command, or null when it has not been named.
    /// </summary>
    [MaxLength(NAME_MAX_LENGTH)]
    public string? Name { get; set; }

    public GameIndex Game { get; set; } = null!;
    public Player Player { get; set; } = null!;
    public CampaignMap CampaignMap { get; set; } = null!;

    /// <summary>
    /// The Units serving under this Command.
    /// </summary>
    /// <remarks>
    /// Every member stands on the same campaign tile as the Command itself. Recruiting creates them together, and a campaign step moves all of them and the Command, or none.
    /// </remarks>
    public virtual ICollection<UnitInstance> Units { get; set; } = [];
}
