using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Enums.Technologies;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AscendantEmpire.Application.Features.Technologies.Services;

/// <inheritdoc cref="IPlayerUnitUnlockService"/>
internal sealed class PlayerUnitUnlockService(ILogger<PlayerUnitUnlockService> logger) : IPlayerUnitUnlockService
{
    public async Task<UnitUnlockResult> ReconcileAsync(AscendantEmpireContext context, int playerId, int roundNumber, CancellationToken cancellationToken)
    {
        // Read back from the tracker, so the discovery that triggered this, still unsaved, is included.
        await context.PlayerTechnologies
            .Where(row => row.PlayerId == playerId)
            .LoadAsync(cancellationToken);

        HashSet<int> discoveredTechnologyIds = [.. context.PlayerTechnologies.Local
            .Where(row => row.PlayerId == playerId && row.Status == TechnologyStatus.Discovered)
            .Select(row => row.TechnologyId)];

        var componentGrants = await context.TechnologyGrants
            .AsNoTracking()
            .Where(grant => grant.TargetType == TechnologyGrantTargetType.UnitComponent && grant.GrantEffect == TechnologyGrantEffect.Unlock)
            .Select(grant => new { grant.TechnologyId, grant.TargetId })
            .ToArrayAsync(cancellationToken);

        int[] grantedComponentIds = [.. componentGrants
            .Where(grant => discoveredTechnologyIds.Contains(grant.TechnologyId))
            .Select(grant => grant.TargetId)
            .Distinct()];

        HashSet<int> unlockedComponentIds = [.. await context.PlayerUnlockedComponents
            .Where(unlock => unlock.PlayerId == playerId)
            .Select(unlock => unlock.UnitComponentId)
            .ToArrayAsync(cancellationToken)];

        // A grant's target carries no foreign key, so one left dangling by a deleted component is skipped rather than failing the save.
        int[] existingGrantedComponentIds = await context.UnitComponents
            .Where(component => grantedComponentIds.Contains(component.Id))
            .Select(component => component.Id)
            .ToArrayAsync(cancellationToken);

        int[] newComponentIds = [.. existingGrantedComponentIds.Where(componentId => !unlockedComponentIds.Contains(componentId))];

        context.PlayerUnlockedComponents.AddRange(newComponentIds.Select(componentId => new PlayerUnlockedComponent
        {
            PlayerId = playerId,
            UnitComponentId = componentId,
            UnlockedOnTurn = roundNumber,
        }));

        unlockedComponentIds.UnionWith(newComponentIds);

        var lockedGlobalTemplates = await context.UnitTemplates
            .AsNoTracking()
            .Where(template => template.GameId == null
                && template.PlayerId == null
                && !template.PlayerStates.Any(state => state.PlayerId == playerId))
            .Select(template => new
            {
                template.Id,
                template.BodyComponentId,
                ComponentIds = template.Components.Select(component => component.UnitComponentId).ToArray()
            })
            .ToArrayAsync(cancellationToken);

        int[] newTemplateIds = [.. lockedGlobalTemplates
            .Where(template => unlockedComponentIds.Contains(template.BodyComponentId) && template.ComponentIds.All(unlockedComponentIds.Contains))
            .Select(template => template.Id)];

        context.PlayerUnlockedTemplates.AddRange(newTemplateIds.Select(templateId => new PlayerUnlockedTemplate
        {
            PlayerId = playerId,
            UnitTemplateId = templateId,
            UnlockedOnTurn = roundNumber,
        }));

        if (newComponentIds.Length > 0 || newTemplateIds.Length > 0)
        {
            logger.LogInformation(
                "Unlocked unit component Id(s) {ComponentIds} and unit template Id(s) {TemplateIds} for player {PlayerId} in Round {RoundNumber}.",
                string.Join(", ", newComponentIds),
                string.Join(", ", newTemplateIds),
                playerId,
                roundNumber);
        }

        return new UnitUnlockResult(newComponentIds, newTemplateIds);
    }
}
