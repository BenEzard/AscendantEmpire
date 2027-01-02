using AscendantEmpire.Domain.Enums.UnitDesigns;

namespace AscendantEmpire.Domain.Entities.UnitDesigns;

/// <summary>
/// Weapon-specific properties for a <see cref="UnitComponent"/> whose type is <c>Weapon</c>.
/// </summary>
/// <remarks>
/// One-to-one with <see cref="UnitComponent"/> (shares its primary key), mirroring
/// <see cref="UnitComponentBody"/>. A weapon is purely offensive: it deals <see cref="Attack"/>
/// damage at a given <see cref="Range"/>, and can only engage the target Domains listed in
/// <see cref="DomainModifiers"/> (each with its own damage multiplier). All damage mitigation
/// lives on armour and bodies, not here.
/// </remarks>
public class UnitComponentWeapon
{
    /// <summary>
    /// The furthest <see cref="MaximumRange"/> a melee weapon can have; anything greater is ranged.
    /// </summary>
    public const int MELEE_MAXIMUM_RANGE = 1;

    /// <summary>
    /// One-to-one with <see cref="UnitComponent"/>; also the primary key.
    /// </summary>
    public int UnitComponentId { get; set; }

    /// <summary>
    /// The damage this weapon deals, split across the five damage types.
    /// </summary>
    public DamageProfile Attack { get; set; } = new();

    /// <summary>
    /// The closest distance (in tiles) the weapon can engage. Together with <see cref="MaximumRange"/>
    /// this forms a range band: a target is in range when its distance is within
    /// <see cref="MinimumRange"/>..<see cref="MaximumRange"/> inclusive. Indirect-fire weapons (e.g.
    /// artillery) use a minimum greater than 1 to create a close-up dead zone they cannot hit.
    /// </summary>
    public int MinimumRange { get; set; }

    /// <summary>
    /// The furthest distance (in tiles) the weapon can engage. Up to <see cref="MELEE_MAXIMUM_RANGE"/> is a melee weapon; greater values are ranged.
    /// </summary>
    public int MaximumRange { get; set; }

    /// <summary>
    /// Whether a ranged weapon's shots arc or fly straight. Null for a melee weapon, and required for a ranged one.
    /// </summary>
    public WeaponTrajectory? Trajectory { get; set; }

    /// <summary>
    /// Whether this weapon is wielded two at a time (e.g. dual pistols). Purely descriptive for now —
    /// it does not yet affect attack calculation.
    /// </summary>
    public bool DualWield { get; set; }

    public UnitComponent UnitComponent { get; set; } = null!;

    /// <summary>
    /// The target Domains this weapon can engage, each with a per-Domain damage multiplier.
    /// A Domain with no row here cannot be attacked by this weapon.
    /// </summary>
    public ICollection<UnitComponentWeaponDomainModifier> DomainModifiers { get; set; } = [];

    /// <summary>
    /// The kinds of ammunition this weapon accepts, up to
    /// <see cref="UnitComponentWeaponAmmunition.MAXIMUM_OPTIONS_PER_WEAPON"/>. An empty collection is a weapon that needs none.
    /// </summary>
    public ICollection<UnitComponentWeaponAmmunition> Ammunition { get; set; } = [];
}
