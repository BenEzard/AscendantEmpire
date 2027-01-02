using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Forces;

namespace AscendantEmpire.Domain.Entities.Battles;

/// <summary>
/// A <see cref="Units.UnitInstance"/> in a Battle, or one piece of it when the Player has divided it.
/// </summary>
/// <remarks>
/// The sizes, troops and wounded of a Unit's rows always add up to the Unit's own, so losses must be taken from both in one save. No row is the original:
/// the Unit is whatever survives of all of them. See "Dividing a Command or a unit" in <c>docs/design/battle-map/combat.md</c>.
/// </remarks>
public class BattleUnit
{
    public int Id { get; set; }

    public int BattleId { get; set; }

    public int UnitInstanceId { get; set; }

    /// <summary>
    /// Which group of its divided Command or Unit this fights in, or null when it is with the part that was not separated.
    /// </summary>
    /// <remarks>
    /// Rows of one Force with the same number form one group, and null counts as a group too.
    /// </remarks>
    public int? BattleGroupNumber { get; set; }

    /// <summary>
    /// The battle map tile it stands on, or null while it waits to be deployed.
    /// </summary>
    public int? BattleMapTileId { get; set; }

    /// <summary>
    /// Its share of the Unit's <see cref="UnitInstance.InitialStrength"/>.
    /// </summary>
    public int Size { get; set; }

    public int HealthyCount { get; set; }

    public int InjuredCount { get; set; }

    /// <summary>
    /// How many battle-map Movement Points (MP) it has left this battle Round.
    /// </summary>
    /// <remarks>
    /// Raw Scale 1,000, matching <see cref="CompiledUnitTemplate.BattlefieldMovementPoints"/>. Filled by <c>ReplenishBattleMovement</c> as each Round opens. Nothing carries over.
    /// </remarks>
    public long BattleMovementRemaining { get; set; }

    /// <summary>
    /// How it travels on the battle map, the same for its whole group.
    /// </summary>
    /// <remarks>
    /// Starts as its <see cref="Command.MovementMode"/>, which a change here never touches.
    /// </remarks>
    public MovementMode MovementMode { get; set; }

    public Battle Battle { get; set; } = null!;

    public UnitInstance UnitInstance { get; set; } = null!;
}
