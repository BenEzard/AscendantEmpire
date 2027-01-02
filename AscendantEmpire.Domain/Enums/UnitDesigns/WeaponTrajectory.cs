namespace AscendantEmpire.Domain.Enums.UnitDesigns;

/// <summary>
/// How a ranged weapon's shots travel, which decides whose sight it can fire on.
/// </summary>
public enum WeaponTrajectory
{
    /// <summary>
    /// Shots arc, so the weapon can hit an enemy seen by any Unit of the same Command.
    /// </summary>
    Arcing,

    /// <summary>
    /// Shots fly straight, so the firing Unit must see the enemy itself.
    /// </summary>
    DirectFire,
}
