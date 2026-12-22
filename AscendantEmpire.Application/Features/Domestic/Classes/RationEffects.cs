using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Enums.Assets;

namespace AscendantEmpire.Application.Features.Domestic.Classes;

/// <summary>
/// What a ration does to a group: the meal it eats, the work it does and the children it has.
/// </summary>
/// <remarks>
/// <para>
/// Productivity and fertility are lookup tables rather than formulas, per thousand so the arithmetic stays integer. Both are starting values to tune; a full
/// ration leaves everything as it was before rations existed. See <c>docs/superpowers/specs/2026-12-22-rations-design.md</c>.
/// </para>
/// <para>
/// A generous ration buys a little more work but no more children, since growth is already bounded by the surplus food.
/// </para>
/// </remarks>
internal static class RationEffects
{
    public const int PER_THOUSAND = 1_000;

    private const long _PERCENT = 100;

    /// <summary>
    /// How much of a full day's work one healthy person on this ration does, per thousand.
    /// </summary>
    public static int ProductivityPerThousand(Ration ration)
    {
        return ration switch
        {
            Ration.Quarter => 400,
            Ration.Half => 700,
            Ration.ThreeQuarters => 900,
            Ration.Full => 1_000,
            Ration.Generous => 1_050,
            _ => throw new ArgumentOutOfRangeException(nameof(ration), ration, "Not a ration.")
        };
    }

    /// <summary>
    /// The share of its children a group on this ration has, per thousand.
    /// </summary>
    public static int FertilityPerThousand(Ration ration)
    {
        return ration switch
        {
            Ration.Quarter => 0,
            Ration.Half => 250,
            Ration.ThreeQuarters => 600,
            Ration.Full => 1_000,
            Ration.Generous => 1_000,
            _ => throw new ArgumentOutOfRangeException(nameof(ration), ration, "Not a ration.")
        };
    }

    /// <summary>
    /// A full meal cut or raised to this ration, rounded down.
    /// </summary>
    public static ScaledAmount ScaleMeal(ScaledAmount fullMeal, Ration ration)
    {
        return ScaledAmount.FromRaw(fullMeal.RawValue * (long)ration / _PERCENT);
    }
}
