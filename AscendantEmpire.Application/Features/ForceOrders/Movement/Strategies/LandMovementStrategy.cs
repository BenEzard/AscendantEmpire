using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.ForceOrders.Movement.Strategies;

/// <summary>
/// Land Forces may cross dry ground only, and need the right capability to cross a river.
/// </summary>
/// <remarks>
/// Water is refused outright rather than merely made expensive. Crossing it at all will eventually need something to carry the Force — a ford, a
/// bridge, or transport — and none of that exists yet, so there is no case in which a land Force belongs on a water tile today.
/// </remarks>
internal sealed class LandMovementStrategy : IMovementDomainStrategy
{
    public DomainType MovementDomain => DomainType.Land;

    public string? GetEntryRefusal(MovementTargetTile target)
    {
        ArgumentNullException.ThrowIfNull(target);

        if (target.IsWater)
        {
            return "Cannot enter water.";
        }

        return null;
    }

    /// <remarks>
    /// On top of the tile rule, only a swimmer crosses a Medium river, and only an amphibious Unit a Large one. An overloaded swimmer still crosses here, unlike on a battle map.
    /// </remarks>
    public string? GetStepRefusal(MovementStep step)
    {
        ArgumentNullException.ThrowIfNull(step);

        string? tileRefusal = GetEntryRefusal(step.Target);

        if (tileRefusal is not null)
        {
            return tileRefusal;
        }

        if (step.Rivers.Crossed == RiverWidth.None || SwimmingRules.HasTag(step.UnitTagCodes, CapabilityTagCodes.AMPHIBIOUS))
        {
            return null;
        }

        if (step.Rivers.Crossed == RiverWidth.Large)
        {
            return "Cannot cross a large river.";
        }

        if (SwimmingRules.HasTag(step.UnitTagCodes, CapabilityTagCodes.WATER_BORNE))
        {
            return null;
        }

        return SwimmingRules.HasTag(step.UnitTagCodes, CapabilityTagCodes.CAN_LEARN_SWIMMING) ? SwimmingRules.NOT_LEARNED_MESSAGE : "Cannot swim across a medium river.";
    }

    /// <remarks>Land Forces are the ones rivers slow down and speed up; see <see cref="RiverMovementRules.GetLandStepCost"/>.</remarks>
    public decimal GetStepCost(MovementStep step)
    {
        return RiverMovementRules.GetLandStepCost(step);
    }
}
