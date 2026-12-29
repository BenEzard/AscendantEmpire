using AscendantEmpire.Domain.Enums.Assets;

namespace AscendantEmpire.Application.Features.Domestic.Classes;

/// <summary>
/// The workers a Settlement's groups make once each is weighted by its ration's productivity.
/// </summary>
internal static class RationedWorkforce
{
    /// <summary>
    /// The whole workers in the groups: each group's healthy people times its ration's productivity, summed and then rounded down.
    /// </summary>
    /// <remarks>
    /// Rounded once over the Settlement rather than per group, so small groups on a short ration still add up to whole workers.
    /// </remarks>
    /// <param name="values">What each ration does, or <see langword="null"/> for the game's own figures.</param>
    public static int Calculate(IEnumerable<(int Healthy, Ration Ration)> groups, RationEffectValues? values = null)
    {
        long perThousand = groups.Sum(group => (long)group.Healthy * RationEffects.ProductivityPerThousand(group.Ration, values));

        return (int)(perThousand / RationEffects.PER_THOUSAND);
    }
}
