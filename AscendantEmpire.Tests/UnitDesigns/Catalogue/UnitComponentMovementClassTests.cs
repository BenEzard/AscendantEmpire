using AscendantEmpire.Application.Features.UnitComponents.Services;
using AscendantEmpire.BackendContracts.UnitDesigns.BulkUpsertUnitComponents;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.UnitDesigns;

using static AscendantEmpire.Tests.UnitDesigns.Shared.UnitDesignPayloads;

namespace AscendantEmpire.Tests.UnitDesigns.Catalogue;

/// <summary>
/// Pins which bodies must state a movement class and which must not.
/// </summary>
/// <remarks>
/// No database: <see cref="UnitComponentReconciler.ValidateComponent"/> is the one check every path that saves a body goes through.
/// </remarks>
[TestFixture]
internal sealed class UnitComponentMovementClassTests
{
    [Test, Description("A Land body with no movement class is refused, since the battle map could not say what the ground costs it.")]
    public void ShouldRejectLandBodyWithoutMovementClass()
    {
        List<string> errors = Validate(DomainType.Land, movementClass: null);

        Assert.That(errors, Has.One.Contains("must state a MovementClass"));
    }

    [TestCase(DomainType.Water, Description = "A ship does not walk, ride or roll.")]
    [TestCase(DomainType.BelowWater, Description = "A submarine does not walk, ride or roll.")]
    [TestCase(DomainType.Air, Description = "An aircraft does not walk, ride or roll.")]
    [TestCase(DomainType.NearEarthOrbit, Description = "A satellite does not walk, ride or roll.")]
    public void ShouldRejectMovementClassOutsideLand(DomainType domain)
    {
        List<string> errors = Validate(domain, MovementClass.Foot);

        Assert.That(errors, Has.One.Contains("only a Land body may have"));
    }

    [Test, Description("A body outside Land is accepted without a movement class, so the rule does not block ships and aircraft.")]
    public void ShouldAcceptNonLandBodyWithoutMovementClass()
    {
        List<string> errors = Validate(DomainType.Water, movementClass: null);

        Assert.That(errors, Is.Empty);
    }

    [Test, Description("A number outside the enum is refused, because catalogue imports carry the class as a number and would otherwise store it.")]
    public void ShouldRejectUndefinedMovementClass()
    {
        List<string> errors = Validate(DomainType.Land, (MovementClass)99);

        Assert.That(errors, Has.One.Contains("undefined MovementClass"));
    }

    private static List<string> Validate(DomainType domain, MovementClass? movementClass)
    {
        UnitComponentDto component = BuildBodyWithSlots();
        component = component with { Body = component.Body! with { MovementDomain = domain, MovementClass = movementClass } };

        List<string> errors = [];

        UnitComponentReconciler.ValidateComponent(component, errors);

        return errors;
    }
}
