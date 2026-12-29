using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Enums.Assets;

namespace AscendantEmpire.Application.Features.Domestic.Classes;

/// <summary>
/// What a ration does to a group: the meal it eats, the work it does and the children it has.
/// </summary>
/// <remarks>
/// <para>
/// Productivity and fertility are lookup tables (<see cref="RationEffectValues"/>) rather than formulas, per thousand so the arithmetic stays integer. Both are starting values to tune; a full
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
    /// <param name="values">The table to read, or <see langword="null"/> for the game's own.</param>
    public static int ProductivityPerThousand(Ration ration, RationEffectValues? values = null)
    {
        return Read((values ?? RationEffectValues.Default).ProductivityPerThousand, ration);
    }

    /// <summary>
    /// The share of its children a group on this ration has, per thousand.
    /// </summary>
    /// <inheritdoc cref="ProductivityPerThousand" path="/param"/>
    public static int FertilityPerThousand(Ration ration, RationEffectValues? values = null)
    {
        return Read((values ?? RationEffectValues.Default).FertilityPerThousand, ration);
    }

    private static int Read(IReadOnlyDictionary<Ration, int> table, Ration ration)
    {
        return table.TryGetValue(ration, out int perThousand) ? perThousand : throw new ArgumentOutOfRangeException(nameof(ration), ration, "Not a ration.");
    }

    /// <summary>
    /// A full meal cut or raised to this ration, rounded down.
    /// </summary>
    public static ScaledAmount ScaleMeal(ScaledAmount fullMeal, Ration ration)
    {
        return ScaledAmount.FromRaw(fullMeal.RawValue * (long)ration / _PERCENT);
    }
}
