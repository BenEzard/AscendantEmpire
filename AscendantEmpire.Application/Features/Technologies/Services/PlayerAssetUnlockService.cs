using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Enums.Technologies;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AscendantEmpire.Application.Features.Technologies.Services;

/// <inheritdoc cref="IPlayerAssetUnlockService"/>
internal sealed class PlayerAssetUnlockService(ILogger<PlayerAssetUnlockService> logger) : IPlayerAssetUnlockService
{
    public async Task ReconcileAsync(AscendantEmpireContext context, int playerId, int roundNumber, CancellationToken cancellationToken)
    {
        // Read back from the tracker, so the discovery that triggered this, still unsaved, is included.
        await context.PlayerTechnologies
            .Where(row => row.PlayerId == playerId)
            .LoadAsync(cancellationToken);

        HashSet<int> discoveredTechnologyIds = [.. context.PlayerTechnologies.Local
            .Where(row => row.PlayerId == playerId && row.Status == TechnologyStatus.Discovered)
            .Select(row => row.TechnologyId)];

        var assetGrants = await context.TechnologyGrants
            .AsNoTracking()
            .Where(grant => grant.TargetType == TechnologyGrantTargetType.Asset && grant.GrantEffect == TechnologyGrantEffect.Unlock)
            .Select(grant => new { grant.TechnologyId, grant.TargetId })
            .ToArrayAsync(cancellationToken);

        int[] grantedAssetIds = [.. assetGrants
            .Where(grant => discoveredTechnologyIds.Contains(grant.TechnologyId))
            .Select(grant => grant.TargetId)
            .Distinct()];

        if (grantedAssetIds.Length == 0)
        {
            return;
        }

        // A grant's target carries no foreign key, so one left dangling by a deleted Asset is skipped rather than failing the save.
        var grantedAssets = await context.Assets
            .AsNoTracking()
            .Where(asset => grantedAssetIds.Contains(asset.Id))
            .Select(asset => new { asset.Id, asset.AssetMetaCategoryId })
            .ToArrayAsync(cancellationToken);

        int[] unlockedAssetIds = await context.PlayerUnlockedAssets
            .Where(unlock => unlock.PlayerId == playerId)
            .Select(unlock => unlock.AssetId)
            .ToArrayAsync(cancellationToken);

        int[] unlockedMetaCategoryIds = await context.PlayerUnlockedAssetMetaCategories
            .Where(unlock => unlock.PlayerId == playerId)
            .Select(unlock => unlock.AssetMetaCategoryId)
            .ToArrayAsync(cancellationToken);

        int[] newAssetIds = [.. grantedAssets.Select(asset => asset.Id).Except(unlockedAssetIds)];
        int[] newMetaCategoryIds = [.. grantedAssets.Select(asset => asset.AssetMetaCategoryId).Except(unlockedMetaCategoryIds)];

        context.PlayerUnlockedAssets.AddRange(newAssetIds.Select(assetId => new PlayerUnlockedAsset
        {
            PlayerId = playerId,
            AssetId = assetId,
            UnlockedOnRound = roundNumber
        }));

        context.PlayerUnlockedAssetMetaCategories.AddRange(newMetaCategoryIds.Select(metaCategoryId => new PlayerUnlockedAssetMetaCategory
        {
            PlayerId = playerId,
            AssetMetaCategoryId = metaCategoryId,
            UnlockedOnRound = roundNumber
        }));

        if (newAssetIds.Length > 0 || newMetaCategoryIds.Length > 0)
        {
            logger.LogInformation(
                "Unlocked Asset Id(s) {AssetIds} and Asset meta-category Id(s) {MetaCategoryIds} for player {PlayerId} in Round {RoundNumber}.",
                string.Join(", ", newAssetIds),
                string.Join(", ", newMetaCategoryIds),
                playerId,
                roundNumber);
        }
    }
}
