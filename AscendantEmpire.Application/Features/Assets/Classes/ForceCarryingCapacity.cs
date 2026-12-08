using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;

namespace AscendantEmpire.Application.Features.Assets.Classes;

/// <summary>
/// What one Force can carry and what it is already carrying, both as raw fixed-point weights.
/// </summary>
/// <remarks>
/// Both capacities already have the Player's modifiers applied, so a caller never re-applies them. Free capacity is derived rather than stored, because a load
/// above the budget is a state the game can reach - a design recompiled smaller, or casualties taken while laden - and only the subtraction knows that it
/// floors at zero.
/// </remarks>
/// <param name="PerIndividualRaw">
/// What one individual carries, which is what a casualty costs the Force. Kept beside the total because the total cannot be divided back into it: a Force of
/// nothing but wounded has a budget of zero and still has a per-individual figure.
/// </param>
internal sealed record ForceCarryingCapacity(long PerIndividualRaw, long CapacityRaw, long CarriedWeightRaw)
{
    /// <summary>A Force with no design figure to read, which can carry nothing.</summary>
    public static ForceCarryingCapacity None { get; } = new(PerIndividualRaw: 0, CapacityRaw: 0, CarriedWeightRaw: 0);

    /// <summary>The weight the Force could still take on.</summary>
    public long FreeRaw =>
        ForceCarryingCapacityCalculator.CalculateFreeCapacity(
            capacity: ScaledAmount.FromRaw(CapacityRaw), 
            carriedWeight: ScaledAmount.FromRaw(CarriedWeightRaw)).RawValue;
}
