using AscendantEmpire.Application.Data;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Maps.MapResources.Services;

/// <summary>
/// Which MapResourceTypes a Player has researched, which decides whether they can use a type that <c>RequiresResearchToExtract</c>.
/// </summary>
/// <remarks>
/// Shared by everything that harvests, takes, feeds from or describes a patch, so a type can never be usable in one and locked in another.
/// </remarks>
internal static class MapResourceResearch
{
    /// <summary>
    /// The ids of every type the Player has researched.
    /// </summary>
    public static async Task<HashSet<int>> ReadResearchedTypeIdsAsync(AscendantEmpireContext context, int gameId, int playerId, CancellationToken cancelToken)
    {
        return [.. await context.PlayerMapResourceTypeKnowledge
            .Where(knowledge => knowledge.GameId == gameId && knowledge.PlayerId == playerId)
            .Where(knowledge => knowledge.ResearchedOnRound != null)
            .Select(knowledge => knowledge.MapResourceTypeId)
            .ToListAsync(cancelToken)];
    }
}
