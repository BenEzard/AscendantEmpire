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
    public static int Calculate(IEnumerable<(int Healthy, Ration Ration)> groups)
    {
        long perThousand = groups.Sum(group => (long)group.Healthy * RationEffects.ProductivityPerThousand(group.Ration));

        return (int)(perThousand / RationEffects.PER_THOUSAND);
    }
}
