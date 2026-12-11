using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Enums.Settlements;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Settlements.Services;

/// <inheritdoc cref="ISettlementCompletionService" />
internal sealed class SettlementCompletionService(
    IAssetBankProvisioningService assetBankProvisioningService,
    ICampParentResolver campParentResolver,
    IAssetNetworkConnectivityService connectivityService,
    ILogger<SettlementCompletionService> logger) : ISettlementCompletionService
{
    public async Task<ServiceResultBase> SetUpCompletedSettlementsAsync(
        AscendantEmpireContext context,
        int gameId,
        int playerId,
        IReadOnlyCollection<int> completedStructureInstanceIds,
        CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(completedStructureInstanceIds);

        // Tracked, because a camp's parent is written onto it.
        List<Settlement> settlements = await context.Settlements
            .Where(settlement => completedStructureInstanceIds.Contains(settlement.StructureInstanceId))
            .OrderBy(settlement => settlement.Id)
            .ToListAsync(cancelToken);

        if (settlements.Count == 0)
        {
            return Succeed();
        }

        int?[] settlementIds = [.. settlements.Select(settlement => (int?)settlement.Id)];

        List<int?> bankedSettlementIds = await context.AssetBanks
            .AsNoTracking()
            .Where(bank => settlementIds.Contains(bank.SettlementId))
            .Select(bank => bank.SettlementId)
            .ToListAsync(cancelToken);

        foreach (Settlement settlement in settlements.Where(settlement => bankedSettlementIds.Contains(settlement.Id) == false))
        {
            ServiceResultBase bankResult = await assetBankProvisioningService.ProvisionForNewSettlementAsync(context, playerId, settlement, cancelToken);

            if (bankResult.HasSucceeded == false)
            {
                logger.LogError("Could not provision an asset bank for completed Settlement Id {SettlementId}: {Errors}",
                    settlement.Id, string.Join("; ", bankResult.Errors));

                return bankResult;
            }
        }

        await context.SaveChangesAsync(cancelToken);

        foreach (Settlement camp in settlements.Where(settlement => settlement.Tier == SettlementTier.Camp))
        {
            ServiceResult<int?> parentResult = await campParentResolver.ResolveAsync(context, gameId, playerId, camp.StructureInstanceId, cancelToken);

            if (parentResult.HasSucceeded == false)
            {
                logger.LogError("Could not resolve a parent settlement for completed camp, Settlement Id {SettlementId}: {Errors}",
                    camp.Id, string.Join("; ", parentResult.Errors));

                return parentResult;
            }

            camp.ParentSettlementId = parentResult.SuccessValue;
        }

        await context.SaveChangesAsync(cancelToken);

        ServiceResultBase reKeyResult = await connectivityService.RecomputeForPlayerAsync(context, playerId, cancelToken);

        if (reKeyResult.HasSucceeded == false)
        {
            logger.LogError("Could not recompute asset networks for Player Id {PlayerId} after completing {Count} settlement(s): {Errors}",
                playerId, settlements.Count, string.Join("; ", reKeyResult.Errors));

            return reKeyResult;
        }

        await context.SaveChangesAsync(cancelToken);

        logger.LogInformation("Set up {Count} completed settlement(s) for Player Id {PlayerId} in Game Id {GameId}.", settlements.Count, playerId, gameId);

        return Succeed();
    }
}
