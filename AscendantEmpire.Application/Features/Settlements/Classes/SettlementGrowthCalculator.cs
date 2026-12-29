using AscendantEmpire.Application.Features.Domestic.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Enums.Assets;

namespace AscendantEmpire.Application.Features.Settlements.Classes;

/// <summary>
/// How many people a Settlement's food surplus adds in a Round, and how they are shared across its groups.
/// </summary>
/// <remarks>
/// <para>
/// Pure integer arithmetic, so the same inputs always give the same people on every machine. Food is a signal only: the surplus buys people but is never spent,
/// and the new people's own meals from the next Round are the cost.
/// </para>
/// <para>
/// See "Growth" in <c>docs/superpowers/specs/2026-12-21-settlement-population-loop-design.md</c>.
/// </para>
/// </remarks>
internal static class SettlementGrowthCalculator
{
    /// <summary>
    /// The surplus rations that buy one new person.
    /// </summary>
    internal const long FOOD_PER_NEW_PERSON = 10;

    /// <summary>
    /// The most a Settlement grows in a Round, per thousand of its eligible healthy people.
    /// </summary>
    internal const int MAX_GROWTH_RATE_PER_THOUSAND = 30;

    private const long _PER_THOUSAND = 1_000;

    /// <summary>
    /// What a Round's harvest left over once the people were fed, in rations. Negative where the harvest fell short.
    /// </summary>
    /// <remarks>
    /// Against at least a full meal, so a short ration never buys children, while a generous one still costs them.
    /// </remarks>
    /// <param name="produced">The food produced this Round, whether or not there was room to store it.</param>
    /// <param name="need">What the people ate on their rations.</param>
    /// <param name="fullNeed">What they would have eaten on a full ration.</param>
    public static ScaledAmount CalculateSurplus(ScaledAmount produced, ScaledAmount need, ScaledAmount fullNeed)
    {
        return produced - (need > fullNeed ? need : fullNeed);
    }

    /// <summary>
    /// The people a Round's surplus adds: as many whole people as the surplus buys, up to the growth cap.
    /// </summary>
    /// <remarks>
    /// The cap never falls below one, or a Settlement too small for the rate to reach a whole person would never grow. The food still binds, so the floor adds
    /// nobody on less than a whole person's surplus.
    /// </remarks>
    /// <param name="surplus">This Round's food produced less this Round's meal, in rations.</param>
    /// <param name="eligibleHealthy">The healthy people of every group that can grow.</param>
    /// <param name="growthRatePerThousand">The growth cap, which a <see cref="GoldenAge"/> raises.</param>
    /// <param name="foodPerNewPerson">The surplus rations that buy one new person.</param>
    public static int CalculateNewPeople(
        ScaledAmount surplus,
        int eligibleHealthy,
        int growthRatePerThousand = MAX_GROWTH_RATE_PER_THOUSAND,
        long foodPerNewPerson = FOOD_PER_NEW_PERSON)
    {
        if (surplus <= ScaledAmount.Zero || eligibleHealthy <= 0)
        {
            return 0;
        }

        long affordable = surplus.RawValue / ScaledAmount.FromWhole(foodPerNewPerson).RawValue;
        long cap = Math.Max(1, eligibleHealthy * (long)growthRatePerThousand / _PER_THOUSAND);

        return (int)Math.Min(affordable, cap);
    }

    /// <summary>
    /// Cuts each group's share of the new people by the fertility of its ration, rounded down.
    /// </summary>
    /// <remarks>Children cut away are simply not born; the surplus was never spent, so nothing is refunded.</remarks>
    /// <returns>The children of each group, in the order given.</returns>
    /// <param name="values">What each ration does, or <see langword="null"/> for the game's own figures.</param>
    public static int[] ApplyFertility(IReadOnlyList<int> shares, IReadOnlyList<Ration> rations, RationEffectValues? values = null)
    {
        return [.. shares.Select((share, index) => (int)((long)share * RationEffects.FertilityPerThousand(rations[index], values) / RationEffects.PER_THOUSAND))];
    }

    /// <summary>
    /// Shares the new people across the groups by healthy headcount, rounded down per group, the remainder to the largest group.
    /// </summary>
    /// <returns>The new people of each group, in the order given. The first of the largest groups takes the remainder on a tie.</returns>
    public static int[] DistributeNewPopulationToGroups(int newPeople, IReadOnlyList<int> healthyByGroup)
    {
        ArgumentNullException.ThrowIfNull(healthyByGroup);

        int[] shares = new int[healthyByGroup.Count];
        long totalHealthy = healthyByGroup.Sum(healthy => (long)healthy);

        if (newPeople <= 0 || totalHealthy <= 0)
        {
            return shares;
        }

        int largestIndex = 0;

        for (int index = 0; index < healthyByGroup.Count; index++)
        {
            shares[index] = (int)((long)newPeople * healthyByGroup[index] / totalHealthy);

            if (healthyByGroup[index] > healthyByGroup[largestIndex])
            {
                largestIndex = index;
            }
        }

        shares[largestIndex] += newPeople - shares.Sum();

        return shares;
    }
}
