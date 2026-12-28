using AscendantEmpire.BackendContracts.Military.GetOrganisationStructure;

namespace AscendantEmpire.Application.Features.Military;

/// <summary>
/// The formation sizes a Player's organisation allows, shared by recruiting and splitting so the two agree.
/// </summary>
public static class FormationSizes
{
    /// <summary>The troops in one formation of each tier the Player may field, smallest first.</summary>
    /// <remarks>
    /// Stops at the first tier too large for the officer who leads it, since every tier above contains it.
    /// </remarks>
    public static List<int> For(OrganisationStructureView structure)
    {
        List<int> sizes = [];
        long size = 1;

        foreach (OrganisationTierView tier in structure.Tiers.OrderBy(tier => tier.TierIndex).Take(structure.MaxTiers))
        {
            size *= tier.Multiplier;

            int maximumSize = structure.RankMaxSoldiers.ElementAtOrDefault(tier.TierIndex - 1) ?? int.MaxValue;

            if (size > maximumSize)
            {
                break;
            }

            sizes.Add((int)size);
        }

        return sizes;
    }
}
