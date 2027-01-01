using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Modifiers;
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

        await ResearchTypesAsync(context, discoveredTechnologyIds, gameId, playerId, roundNumber, cancellationToken);
        await ReconcileUnlocksAsync(context, discoveredTechnologyIds, gameId, playerId, cancellationToken);
        await ReconcileLikelihoodModifiersAsync(context, discoveredTechnologyIds, gameId, playerId, cancellationToken);
    }

    private async Task ResearchTypesAsync(
        AscendantEmpireContext context,
        HashSet<int> discoveredTechnologyIds,
        int gameId,
        int playerId,
        int roundNumber,
        CancellationToken cancellationToken)
    {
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

    private static async Task ReconcileUnlocksAsync(
        AscendantEmpireContext context,
        HashSet<int> discoveredTechnologyIds,
        int gameId,
        int playerId,
        CancellationToken cancellationToken)
    {
        UnlockKey[] grants = await context.TechnologyMapResourceUnlockGrants
            .Select(grant => new UnlockKey(grant.TechnologyId, grant.MapResourceTypeId, grant.LayerNumber))
            .ToArrayAsync(cancellationToken);

        HashSet<UnlockKey> wanted = [.. grants.Where(grant => discoveredTechnologyIds.Contains(grant.TechnologyId))];

        Dictionary<UnlockKey, PlayerMapResourceSwitch> held = await context.PlayerMapResourceSwitches
            .Where(row => row.PlayerId == playerId && row.SourceType == ModifierSourceType.Technology)
            .Where(row => row.Kind == MapResourceSwitchKind.Discovery || row.Kind == MapResourceSwitchKind.SurveyLayer)
            .ToDictionaryAsync(row => new UnlockKey(row.SourceId, row.MapResourceTypeId, row.LayerNumber), cancellationToken);

        context.PlayerMapResourceSwitches.RemoveRange(held.Where(row => wanted.Contains(row.Key) == false).Select(row => row.Value));

        context.PlayerMapResourceSwitches.AddRange(wanted.Where(key => held.ContainsKey(key) == false).Select(key => new PlayerMapResourceSwitch
        {
            GameId = gameId,
            PlayerId = playerId,
            SourceType = ModifierSourceType.Technology,
            SourceId = key.TechnologyId,
            Kind = key.LayerNumber is null ? MapResourceSwitchKind.Discovery : MapResourceSwitchKind.SurveyLayer,
            MapResourceTypeId = key.MapResourceTypeId,
            LayerNumber = key.LayerNumber,
            IsEnabled = true
        }));
    }

    private static async Task ReconcileLikelihoodModifiersAsync(
        AscendantEmpireContext context,
        HashSet<int> discoveredTechnologyIds,
        int gameId,
        int playerId,
        CancellationToken cancellationToken)
    {
        var grants = await context.TechnologyMapResourceDiscoveryGrants
            .Select(grant => new { Key = new LikelihoodKey(grant.TechnologyId, grant.MapResourceTypeId, grant.MapResourceCategoryId), grant.FlatValue, grant.PercentValue })
            .ToArrayAsync(cancellationToken);

        var wanted = grants
            .Where(grant => discoveredTechnologyIds.Contains(grant.Key.TechnologyId))
            .ToDictionary(grant => grant.Key);

        Dictionary<LikelihoodKey, PlayerMapResourceModifier> held = await context.PlayerMapResourceModifiers
            .Where(row => row.PlayerId == playerId && row.SourceType == ModifierSourceType.Technology && row.Target == MapResourceModifierTarget.DiscoveryLikelihood)
            .ToDictionaryAsync(row => new LikelihoodKey(row.SourceId, row.MapResourceTypeId, row.MapResourceCategoryId), cancellationToken);

        context.PlayerMapResourceModifiers.RemoveRange(held.Where(row => wanted.ContainsKey(row.Key) == false).Select(row => row.Value));

        foreach (var grant in wanted.Values)
        {
            if (held.TryGetValue(grant.Key, out PlayerMapResourceModifier? modifier) == false)
            {
                modifier = new PlayerMapResourceModifier
                {
                    GameId = gameId,
                    PlayerId = playerId,
                    SourceType = ModifierSourceType.Technology,
                    SourceId = grant.Key.TechnologyId,
                    MapResourceTypeId = grant.Key.MapResourceTypeId,
                    MapResourceCategoryId = grant.Key.MapResourceCategoryId,
                    Target = MapResourceModifierTarget.DiscoveryLikelihood
                };

                context.PlayerMapResourceModifiers.Add(modifier);
            }

            modifier.FlatValue = grant.FlatValue;
            modifier.PercentValue = grant.PercentValue;
        }
    }

    private readonly record struct UnlockKey(int TechnologyId, int MapResourceTypeId, int? LayerNumber);

    private readonly record struct LikelihoodKey(int TechnologyId, int? MapResourceTypeId, int? MapResourceCategoryId);
}
