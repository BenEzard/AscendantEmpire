using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Enums.Technologies;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AscendantEmpire.Application.Features.Technologies.Services;

/// <inheritdoc cref="IPlayerMapResourceResearchService"/>
internal sealed class PlayerMapResourceResearchService(ILogger<PlayerMapResourceResearchService> logger) : IPlayerMapResourceResearchService
{
    public async Task ReconcileAsync(AscendantEmpireContext context, int gameId, int playerId, int roundNumber, CancellationToken cancellationToken)
    {
        // Read back from the tracker, so the discovery that triggered this, still unsaved, is included.
        await context.PlayerTechnologies
            .Where(row => row.PlayerId == playerId)
            .LoadAsync(cancellationToken);

        HashSet<int> discoveredTechnologyIds = [.. context.PlayerTechnologies.Local
            .Where(row => row.PlayerId == playerId && row.Status == TechnologyStatus.Discovered)
            .Select(row => row.TechnologyId)];

        var typeGrants = await context.TechnologyGrants
            .AsNoTracking()
            .Where(grant => grant.TargetType == TechnologyGrantTargetType.MapResourceType && grant.GrantEffect == TechnologyGrantEffect.Unlock)
            .Select(grant => new { grant.TechnologyId, grant.TargetId })
            .ToArrayAsync(cancellationToken);

        int[] grantedTypeIds = [.. typeGrants
            .Where(grant => discoveredTechnologyIds.Contains(grant.TechnologyId))
            .Select(grant => grant.TargetId)
            .Distinct()];

        if (grantedTypeIds.Length == 0)
        {
            return;
        }

        // A grant's target carries no foreign key, so one left dangling by a deleted type is skipped rather than failing the save.
        int[] existingTypeIds = await context.MapResourceTypes
            .Where(type => grantedTypeIds.Contains(type.Id))
            .Select(type => type.Id)
            .ToArrayAsync(cancellationToken);

        Dictionary<int, PlayerMapResourceTypeKnowledge> knowledgeByTypeId = await context.PlayerMapResourceTypeKnowledge
            .Where(knowledge => knowledge.PlayerId == playerId && existingTypeIds.Contains(knowledge.MapResourceTypeId))
            .ToDictionaryAsync(knowledge => knowledge.MapResourceTypeId, cancellationToken);

        List<int> researchedTypeIds = [];

        foreach (int typeId in existingTypeIds)
        {
            if (knowledgeByTypeId.TryGetValue(typeId, out PlayerMapResourceTypeKnowledge? knowledge) == false)
            {
                knowledge = new PlayerMapResourceTypeKnowledge { GameId = gameId, PlayerId = playerId, MapResourceTypeId = typeId };
                context.PlayerMapResourceTypeKnowledge.Add(knowledge);
            }

            if (knowledge.ResearchedOnRound is null)
            {
                knowledge.ResearchedOnRound = roundNumber;
                researchedTypeIds.Add(typeId);
            }
        }

        if (researchedTypeIds.Count > 0)
        {
            logger.LogInformation(
                "Researched MapResourceType Id(s) {MapResourceTypeIds} for player {PlayerId} in Round {RoundNumber}.",
                string.Join(", ", researchedTypeIds),
                playerId,
                roundNumber);
        }
    }
}
