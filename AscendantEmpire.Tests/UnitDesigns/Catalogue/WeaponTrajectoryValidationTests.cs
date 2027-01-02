using AscendantEmpire.Application.Features.UnitComponents.Services;
using AscendantEmpire.BackendContracts.UnitDesigns.BulkUpsertUnitComponents;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Enums.UnitDesigns;

using static AscendantEmpire.Tests.UnitDesigns.Shared.UnitDesignPayloads;

namespace AscendantEmpire.Tests.UnitDesigns.Catalogue;

/// <summary>
/// Pins which weapons must state a <see cref="WeaponTrajectory"/>.
/// </summary>
internal sealed class WeaponTrajectoryValidationTests
{
    [Test, Description("A weapon is accepted only when it is ranged and states a trajectory, or is melee and states none, since combat reads it for every ranged weapon.")]
    public void ValidateComponent_RequiresTrajectoryOnExactlyTheRangedWeapons(
        [Values(0, UnitComponentWeapon.MELEE_MAXIMUM_RANGE, UnitComponentWeapon.MELEE_MAXIMUM_RANGE + 1)] int maximumRange,
        [Values(null, WeaponTrajectory.Arcing, WeaponTrajectory.DirectFire)] WeaponTrajectory? trajectory)
    {
        UnitComponentDto component = BuildWeapon(WEAPON_CODE);
        UnitComponentDto weapon = component with
        {
            Weapon = component.Weapon! with { MinimumRange = 0, MaximumRange = maximumRange, Trajectory = trajectory },
        };
        List<string> errors = [];

        UnitComponentReconciler.ValidateComponent(weapon, errors);

        bool isRanged = maximumRange > UnitComponentWeapon.MELEE_MAXIMUM_RANGE;
        bool hasTrajectory = trajectory is not null;
        Assert.That(errors, isRanged == hasTrajectory ? Is.Empty : Has.One.Contains(WEAPON_CODE));
    }
}
