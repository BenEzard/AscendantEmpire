using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Features.Military.Handlers;
using AscendantEmpire.BackendContracts.Military.GetOrganisationStructure;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Enums.UnitDesigns;

using static AscendantEmpire.Application.Common.ServiceResultBase;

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

    /// <summary>The same sizes for the organisation a tag names, or none when it cannot be read.</summary>
    internal static async Task<IReadOnlyCollection<int>> ReadAsync(IMediator mediator, int playerId, int tagId, CancellationToken cancelToken)
    {
        ServiceResult<OrganisationStructureView> result = await mediator.Send(new GetOrganisationStructureRequest(playerId, tagId), cancelToken);

        return result is { HasSucceeded: true, SuccessValue: OrganisationStructureView structure } ? For(structure) : [];
    }

    /// <summary>The same sizes for each commissioned organisation among these tags, by tag id.</summary>
    internal static async Task<Dictionary<int, IReadOnlyCollection<int>>> ReadCommissionedAsync(IMediator mediator, int playerId, IEnumerable<Tag?> tags, CancellationToken cancelToken)
    {
        Dictionary<int, IReadOnlyCollection<int>> sizesByTagId = [];

        foreach (int tagId in tags.OfType<Tag>().Where(tag => tag.LeadershipModel != LeadershipModel.Unled).Select(tag => tag.Id).Distinct())
        {
            sizesByTagId[tagId] = await ReadAsync(mediator, playerId, tagId, cancelToken);
        }

        return sizesByTagId;
    }
}
