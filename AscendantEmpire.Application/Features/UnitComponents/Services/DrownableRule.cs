using AscendantEmpire.Domain.Entities.UnitDesigns;

namespace AscendantEmpire.Application.Features.UnitComponents.Services;

/// <summary>
/// Decides whether a Unit that can swim is carrying too much to do so.
/// </summary>
/// <remarks>
/// <para>
/// A swimmer drowns when the parts fitted to its body weigh more than a quarter of the body's Power. Exactly a quarter is still safe. The body's own weight does
/// not count, for the same reason it does not in <see cref="BattleMovementCalculator"/>.
/// </para>
/// <para>
/// <see cref="CapabilityTagCodes.AMPHIBIOUS"/> is deliberately not a swimming tag: such a Unit crosses rivers and lakes whatever it carries.
/// </para>
/// </remarks>
internal static class DrownableRule
{
    /// <summary>
    /// The tags that let a Unit swim, and so can be lost to a heavy load. A new swimming tag only has to be added here.
    /// </summary>
    private static readonly HashSet<string> _swimmingTagCodes = new(UnitComponentReconciler.CODE_COMPARER) { CapabilityTagCodes.WATER_BORNE, CapabilityTagCodes.CAN_LEARN_SWIMMING };

    /// <summary>
    /// How many times over its carried weight a body's Power has to be for it to swim.
    /// </summary>
    private const long _MINIMUM_POWER_TO_WEIGHT_RATIO = 4;

    /// <summary>
    /// Whether a Unit with these tags drowns under this load.
    /// </summary>
    /// <param name="tagCodes">Every tag code carried by the body and its fitted components.</param>
    /// <param name="bodyPowerRaw">The body's Power, raw Scale-1,000.</param>
    /// <param name="carriedWeightRaw">The summed weight of the fitted components, raw Scale-1,000, without the body's own weight.</param>
    public static bool IsDrownable(IEnumerable<string> tagCodes, long bodyPowerRaw, long carriedWeightRaw)
    {
        return tagCodes.Any(_swimmingTagCodes.Contains) && carriedWeightRaw * _MINIMUM_POWER_TO_WEIGHT_RATIO > bodyPowerRaw;
    }
}
