using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.UnitComponents.Services;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Enums.Technologies;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.ForceOrders.Movement;

/// <summary>
/// Decides which Units have learned to swim, for the campaign map and the battle map alike.
/// </summary>
/// <remarks>
/// A Unit that can learn is given <see cref="CapabilityTagCodes.WATER_BORNE"/> once its Player has discovered Swimming, so the movement rules only ever ask about that one tag.
/// </remarks>
internal static class SwimmingRules
{
    internal const string TECHNOLOGY_CODE = "Swimming";
    internal const string NOT_LEARNED_MESSAGE = "Your people have not learned to swim.";

    internal static async Task<bool> HasDiscoveredSwimmingAsync(AscendantEmpireContext context, int playerId, CancellationToken cancelToken)
    {
        return await context.PlayerTechnologies
            .AnyAsync(row => row.PlayerId == playerId && row.Status == TechnologyStatus.Discovered && row.Technology.Code == TECHNOLOGY_CODE, cancelToken);
    }

    /// <summary>
    /// A template's compiled tags, with what its Player has learned added.
    /// </summary>
    internal static List<string> AddLearnedTags(List<string> compiledTagCodes, bool hasDiscoveredSwimming)
    {
        return hasDiscoveredSwimming && HasTag(compiledTagCodes, CapabilityTagCodes.CAN_LEARN_SWIMMING)
            ? [.. compiledTagCodes, CapabilityTagCodes.WATER_BORNE]
            : compiledTagCodes;
    }

    internal static bool HasTag(IReadOnlyCollection<string> tagCodes, string tagCode)
    {
        return tagCodes.Contains(tagCode, UnitComponentReconciler.CODE_COMPARER);
    }
}
