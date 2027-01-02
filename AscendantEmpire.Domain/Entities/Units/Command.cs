using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Enums.Forces;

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
/// Its <see cref="Officers"/> are appointed once, when it is created. A Command of only Unled Units has none, and so no commander.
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

    /// <summary>
    /// How this Command travels on the campaign map, kept until its Player changes it.
    /// </summary>
    /// <remarks>
    /// A Command that is building counts as <see cref="Enums.Forces.MovementMode.Unafraid"/> whatever this holds, and returns to this if the building is cancelled.
    /// </remarks>
    public MovementMode MovementMode { get; set; }

    /// <summary>
    /// The modes this Command has acted in and then left since its Turn opened. Its current mode is added only when it is left.
    /// </summary>
    /// <remarks>Kept through the other Players' Turns and the start-of-Round roll, and cleared when its next Turn opens. See <c>MovementModeRules</c>.</remarks>
    public MovementModes ActedMovementModes { get; set; }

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

    /// <summary>
    /// The chain of officers leading this Command. The commander is the one with no superior.
    /// </summary>
    public virtual ICollection<CommandOfficer> Officers { get; set; } = [];
}
