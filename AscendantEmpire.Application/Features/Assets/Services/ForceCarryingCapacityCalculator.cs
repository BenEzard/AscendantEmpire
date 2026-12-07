using AscendantEmpire.Application.Helpers.ScaledNumerics;

namespace AscendantEmpire.Application.Features.Assets.Services;

/// <summary>
/// Works out how much weight a Force can carry, from its design's per-individual figure and the Player's summed modifiers.
/// </summary>
/// <remarks>
/// <para>
/// <c>Base + Base × ΣPercent + ΣFlat</c>, floored at 0 - the formula every Player modifier family uses, with the compiled design figure in the place of the
/// base. Pure and static like <see cref="ExtractionEfficiencyCalculator"/>, so the context action's strategy, the options endpoint and the write path share one
/// definition of what a Force can carry rather than each deriving it.
/// </para>
/// <para>
/// Carrying Capacity is a weight budget for what a Force hauls, and is unrelated to <c>UnitComponent.Weight</c> and to the battle-map movement that component
/// weight feeds through <c>BattleMovementCalculator</c>. A laden Force moves no slower than an empty one.
/// </para>
/// </remarks>
internal static class ForceCarryingCapacityCalculator
{
    /// <summary>
    /// The lowest the summed percentage may go: −100%, which removes the whole base and no more.
    /// </summary>
    private static readonly ScaledPercent _MINIMUM_PERCENT_TOTAL = ScaledPercent.FromRaw(-ScaledPercent.Scale);

    /// <summary>
    /// Applies a Player's summed modifiers to the capacity one individual of a design carries.
    /// </summary>
    /// <remarks>
    /// The percentage scales the compiled figure alone and the flat part is added afterwards, so a flat grant is never multiplied by a percentage one.
    /// </remarks>
    /// <param name="compiledCapacity">The design's own per-individual figure, from <c>CompiledUnitTemplate.CarryingCapacity</c>.</param>
    /// <param name="flatTotal">The sum of every applicable modifier's flat part, in capacity units. May be negative.</param>
    /// <param name="percentTotal">The sum of every applicable modifier's percentage part, as a share of the compiled figure. May be negative.</param>
    /// <returns>The per-individual capacity, never negative.</returns>
    public static ScaledAmount CalculatePerIndividual(ScaledAmount compiledCapacity, ScaledAmount flatTotal, ScaledPercent percentTotal)
    {
        ScaledPercent flooredPercentTotal = percentTotal.RawValue < _MINIMUM_PERCENT_TOTAL.RawValue ? _MINIMUM_PERCENT_TOTAL : percentTotal;

        ScaledAmount perIndividual = compiledCapacity.AddBonus(flooredPercentTotal) + flatTotal;

        return perIndividual < ScaledAmount.Zero ? ScaledAmount.Zero : perIndividual;
    }

    /// <summary>
    /// Scales a per-individual capacity up to the whole Force's budget.
    /// </summary>
    /// <remarks>
    /// Reads the healthy count alone because the wounded carry nothing, which is the rule the flat placeholder in <c>TakeResourcesRules</c> already followed.
    /// Widened to <see cref="Int128"/> for the multiply and saturated rather than checked: a budget is compared against weights, so a Force whose design and
    /// technologies put it past a <see cref="long"/> should read as "more than anything weighs" rather than throw at a caller that cannot act on it.
    /// </remarks>
    /// <param name="perIndividual">The per-individual capacity, from <see cref="CalculatePerIndividual"/>.</param>
    /// <param name="healthyCount">The Force's healthy individuals. Zero or fewer carries nothing.</param>
    /// <returns>The Force's whole budget, never negative.</returns>
    public static ScaledAmount CalculateForceCapacity(ScaledAmount perIndividual, int healthyCount)
    {
        if (healthyCount <= 0 || perIndividual <= ScaledAmount.Zero)
        {
            return ScaledAmount.Zero;
        }

        Int128 forceCapacity = (Int128)perIndividual.RawValue * healthyCount;

        return forceCapacity > long.MaxValue ? ScaledAmount.FromRaw(long.MaxValue) : ScaledAmount.FromRaw((long)forceCapacity);
    }

    /// <summary>
    /// How much weight a Force could still take on, given what it is already carrying.
    /// </summary>
    /// <remarks>
    /// Floored at zero because a load above the budget is a state the game can reach - a design recompiled smaller, or casualties taken while laden - and
    /// the rule for one is that it keeps what it has and simply cannot add.
    /// </remarks>
    public static ScaledAmount CalculateFreeCapacity(ScaledAmount capacity, ScaledAmount carriedWeight)
    {
        ScaledAmount free = capacity - carriedWeight;

        return free < ScaledAmount.Zero ? ScaledAmount.Zero : free;
    }

    /// <summary>
    /// What a quantity of an Asset weighs, as a raw fixed-point weight.
    /// </summary>
    /// <remarks>
    /// Both figures are raw, so the scale has to come back out of their product, widened to <see cref="Int128"/> first - the same arithmetic
    /// <c>TakeResourcesRules.CalculateAssetAmountRaw</c> does when it prices a take.
    /// </remarks>
    public static long CalculateWeightRaw(long quantityRaw, long carryingWeightRaw)
    {
        if (quantityRaw <= 0 || carryingWeightRaw <= 0)
        {
            return 0;
        }

        return (long)((Int128)quantityRaw * carryingWeightRaw / ScaledAmount.Scale);
    }
}
