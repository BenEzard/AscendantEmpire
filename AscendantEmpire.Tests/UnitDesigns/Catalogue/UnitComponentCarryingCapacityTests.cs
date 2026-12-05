using AscendantEmpire.Application.Features.UnitComponents.Services;
using AscendantEmpire.BackendContracts.UnitDesigns.BulkUpsertUnitComponents;

using static AscendantEmpire.Tests.UnitDesigns.Shared.UnitDesignPayloads;

namespace AscendantEmpire.Tests.UnitDesigns.Catalogue;

/// <summary>
/// Pins where a component must state a Carrying Capacity and where it may leave one unstated.
/// </summary>
/// <remarks>
/// No database: the rule is a pure function of the payload. <see cref="UnitComponentReconciler.ValidateComponent"/> is called directly, the way
/// <see cref="UnitComponentSupplyRequirementTests"/> calls the supply-requirement validator.
/// </remarks>
[TestFixture]
internal sealed class UnitComponentCarryingCapacityTests
{
    [Test, Description("A Body upserted with no Carrying Capacity is refused by name, since a required-looking column with no value would author a silent zero no validation could tell from a deliberate one.")]
    public void ShouldRejectBodyWithoutCarryingCapacity()
    {
        UnitComponentDto body = BuildBodyWithSlots() with { CarryingCapacity = null };

        List<string> errors = Validate(body);

        Assert.That(errors, Has.Some.Contains($"Component '{BODY_CODE}' is a Body and must state a CarryingCapacity."));
    }

    [Test, Description("A Body stating an explicit zero is accepted, because a design whose individuals genuinely carry nothing is a real design.")]
    public void ShouldAcceptBodyWithZeroCarryingCapacity()
    {
        UnitComponentDto body = BuildBodyWithSlots() with { CarryingCapacity = 0 };

        List<string> errors = Validate(body);

        Assert.That(errors, Is.Empty);
    }

    [Test, Description("A non-Body component may leave Carrying Capacity null, which is how a component that adds no carrying capacity says so.")]
    public void ShouldAcceptNonBodyWithoutCarryingCapacity()
    {
        UnitComponentDto weapon = BuildWeapon("test_weapon") with { CarryingCapacity = null };

        List<string> errors = Validate(weapon);

        Assert.That(errors, Is.Empty);
    }

    private static List<string> Validate(UnitComponentDto component)
    {
        List<string> errors = [];

        UnitComponentReconciler.ValidateComponent(component, errors);

        return errors;
    }
}
