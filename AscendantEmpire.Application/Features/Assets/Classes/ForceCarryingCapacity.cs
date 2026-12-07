using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;

namespace AscendantEmpire.Application.Features.Assets.Classes;

/// <summary>
/// What one Force can carry and what it is already carrying, both as raw fixed-point weights.
/// </summary>
/// <remarks>
/// <see cref="CapacityRaw"/> already has the Player's modifiers applied, so a caller never re-applies them. Free capacity is derived rather than stored,
/// because a load above the budget is a state the game can reach - a design recompiled smaller, or casualties taken while laden - and only the subtraction
/// knows that it floors at zero.
/// </remarks>
internal sealed record ForceCarryingCapacity(long CapacityRaw, long CarriedWeightRaw)
{
    /// <summary>A Force with no design figure to read, which can carry nothing.</summary>
    public static ForceCarryingCapacity None { get; } = new(0, 0);

    /// <summary>The weight the Force could still take on.</summary>
    public long FreeRaw =>
        ForceCarryingCapacityCalculator.CalculateFreeCapacity(ScaledAmount.FromRaw(CapacityRaw), ScaledAmount.FromRaw(CarriedWeightRaw)).RawValue;
}
