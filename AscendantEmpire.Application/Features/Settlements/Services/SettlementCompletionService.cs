using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Classes;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Enums.Assets;
using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.Domain.Enums.Notifications;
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
    IAssetBankCreditService creditService,
    ILogger<SettlementCompletionService> logger) : ISettlementCompletionService
{
    public async Task<ServiceResultBase> SetUpCompletedSettlementsAsync(
        AscendantEmpireContext context,
        int gameId,
        int playerId,
        IReadOnlyCollection<int> completedStructureInstanceIds,
        IReadOnlyCollection<BuilderCargo> builderCargo,
        IReadOnlyCollection<BuilderPeople> builderPeople,
        CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(completedStructureInstanceIds);
        ArgumentNullException.ThrowIfNull(builderCargo);
        ArgumentNullException.ThrowIfNull(builderPeople);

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

        await NumberOwnTilesFirstAsync(context, settlements, cancelToken);

        ServiceResultBase buildingResult = await AddStorageBuildingsAsync(context, settlements, cancelToken);

        if (buildingResult.HasSucceeded == false)
        {
            logger.LogError("Could not give {Count} completed settlement(s) of Player Id {PlayerId} their storage buildings: {Errors}",
                settlements.Count, playerId, string.Join("; ", buildingResult.Errors));

            return buildingResult;
        }

        await RecordFirstVillageAsync(context, gameId, playerId, settlements, cancelToken);

        await context.SaveChangesAsync(cancelToken);

        foreach (Settlement camp in settlements.Where(settlement => settlement.Tier == SettlementTier.Camp))
        {
            int? settlerHomeSettlementId = builderPeople.FirstOrDefault(people => people.StructureInstanceId == camp.StructureInstanceId)?.HomeSettlementId;

            ServiceResult<int?> parentResult = await campParentResolver.ResolveAsync(context, gameId, playerId, camp.StructureInstanceId, settlerHomeSettlementId, cancelToken);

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

        await SettleBuilderPeopleAsync(context, settlements, builderPeople, cancelToken);

        ServiceResultBase cargoResult = await BankBuilderCargoAsync(context, playerId, settlements, builderCargo, cancelToken);

        if (cargoResult.HasSucceeded == false)
        {
            logger.LogError("Could not bank the builders' cargo for Player Id {PlayerId} after completing {Count} settlement(s): {Errors}",
                playerId, settlements.Count, string.Join("; ", cargoResult.Errors));

            return cargoResult;
        }

        logger.LogInformation("Set up {Count} completed settlement(s) for Player Id {PlayerId} in Game Id {GameId}.", settlements.Count, playerId, gameId);

        return Succeed();
    }

    /// <summary>
    /// Records the Player's first village, if one of these is it, and tells them of the golden age it starts. Stages, never saves.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Any other village the Player founded and completed rules it out, standing or lost. That covers Games begun before milestones were recorded, whose first village
    /// has no row.
    /// </para>
    /// <para>
    /// Of several completed together, the one founded first is the first, which the lowest id gives.
    /// </para>
    /// </remarks>
    private async Task RecordFirstVillageAsync(AscendantEmpireContext context, int gameId, int playerId, IReadOnlyCollection<Settlement> settlements, CancellationToken cancelToken)
    {
        Settlement? village = settlements.Where(settlement => settlement.Tier >= SettlementTier.Village).MinBy(settlement => settlement.Id);

        if (village is null)
        {
            return;
        }

        bool isRecorded = await context.PlayerMilestones
            .AnyAsync(milestone => milestone.PlayerId == playerId && milestone.MilestoneType == PlayerMilestoneType.FirstVillageCompleted, cancelToken);

        if (isRecorded)
        {
            return;
        }

        int[] completedIds = [.. settlements.Select(settlement => settlement.Id)];

        bool hasEarlierVillage = await context.Settlements
            .WhereComplete()
            .Where(settlement => settlement.FoundingPlayerId == playerId && settlement.Tier >= SettlementTier.Village)
            .AnyAsync(settlement => completedIds.Contains(settlement.Id) == false, cancelToken);

        if (hasEarlierVillage)
        {
            return;
        }

        // The same Turn that FeedSettlements skips the village's meal by, so the two agree on which Round it was completed in.
        int? completedOnRound = await context.StructureInstances
            .Where(structure => structure.Id == village.StructureInstanceId)
            .SelectMany(structure => context.PlayerTurns.Where(turn => turn.Id == structure.CompletedOnTurnId))
            .Select(turn => (int?)turn.RoundNumber)
            .SingleOrDefaultAsync(cancelToken);

        if (completedOnRound is not int roundNumber)
        {
            logger.LogError("Settlement Id {SettlementId} was completed outside any Turn, so it was not recorded as the first village of Player Id {PlayerId}.", village.Id, playerId);

            return;
        }

        context.PlayerMilestones.Add(new PlayerMilestone
        {
            PlayerId = playerId,
            MilestoneType = PlayerMilestoneType.FirstVillageCompleted,
            ReachedOnRound = roundNumber,
            SettlementId = village.Id
        });

        // Read the Round after, which is the golden age's first.
        context.PlayerNotifications.Add(new PlayerNotification
        {
            GameId = gameId,
            PlayerId = playerId,
            RoundNumber = roundNumber,
            NotificationType = PlayerNotificationType.GoldenAgeBegun,
            SubjectType = PlayerNotificationSubjectType.Settlement,
            SubjectId = village.Id
        });

        logger.LogInformation("Settlement Id {SettlementId} is the first village of Player Id {PlayerId}, completed in Round {RoundNumber}.", village.Id, playerId, roundNumber);
    }

    /// <summary>
    /// Writes each builder's people into the bank of the Settlement it built, adding to a segment of the same cohort where the bank already holds one.
    /// </summary>
    private static async Task SettleBuilderPeopleAsync(
        AscendantEmpireContext context,
        IReadOnlyCollection<Settlement> settlements,
        IReadOnlyCollection<BuilderPeople> builderPeople,
        CancellationToken cancelToken)
    {
        Dictionary<int, int> settlementIdByStructureId = settlements.ToDictionary(settlement => settlement.StructureInstanceId, settlement => settlement.Id);

        BuilderPeople[] arriving =
        [
            .. builderPeople.Where(people => people.HealthyCount + people.InjuredCount > 0 && settlementIdByStructureId.ContainsKey(people.StructureInstanceId))
        ];

        if (arriving.Length == 0)
        {
            return;
        }

        int?[] settlementIds = [.. arriving.Select(people => (int?)settlementIdByStructureId[people.StructureInstanceId]).Distinct()];

        // Tracked, with their segments, because an arriving cohort may add to one.
        List<AssetBank> banks = await context.AssetBanks
            .Include(bank => bank.PopulationSegments)
            .Where(bank => settlementIds.Contains(bank.SettlementId))
            .ToListAsync(cancelToken);

        foreach (BuilderPeople people in arriving)
        {
            int settlementId = settlementIdByStructureId[people.StructureInstanceId];
            AssetBank bank = banks.Single(b => b.SettlementId == settlementId);

            PopulationSegment? segment = bank.PopulationSegments.FirstOrDefault(s => s.AssetId == people.PopulationAssetId
                && s.NationalityPlayerId == people.NationalityPlayerId
                && s.ControlledSinceRound == people.ControlledSinceRound);

            if (segment is null)
            {
                segment = new PopulationSegment
                {
                    AssetId = people.PopulationAssetId,
                    NationalityPlayerId = people.NationalityPlayerId,
                    ControlledSinceRound = people.ControlledSinceRound
                };

                bank.PopulationSegments.Add(segment);
            }

            segment.HealthyCount += people.HealthyCount;
            segment.SickCount += people.InjuredCount;
        }

        await context.SaveChangesAsync(cancelToken);
    }

    /// <summary>
    /// Opens each Settlement's expansion order with its own tile, numbered 1 and harvested, unless it already has one.
    /// </summary>
    private static async Task NumberOwnTilesFirstAsync(AscendantEmpireContext context, IReadOnlyCollection<Settlement> settlements, CancellationToken cancelToken)
    {
        int[] settlementIds = [.. settlements.Select(settlement => settlement.Id)];

        var ownTiles = await context.Settlements
            .AsNoTracking()
            .Where(settlement => settlementIds.Contains(settlement.Id))
            .Where(settlement => context.SettlementExpansionTiles.Any(tile => tile.SettlementId == settlement.Id && tile.ExpansionOrder == 1) == false)
            .Select(settlement => new { settlement.Id, settlement.StructureInstance.CampaignMapTileId })
            .ToListAsync(cancelToken);

        context.SettlementExpansionTiles.AddRange(ownTiles.Select(ownTile => new SettlementExpansionTile
        {
            SettlementId = ownTile.Id,
            CampaignMapId = ownTile.CampaignMapTileId,
            ExpansionOrder = 1,
            Status = SettlementExpansionStatus.Harvested,
            Selection = SettlementTileSelection.Player
        }));
    }

    /// <summary>
    /// Stands the finished storage building of its tier in each Settlement, unless it already has one.
    /// </summary>
    private static async Task<ServiceResultBase> AddStorageBuildingsAsync(AscendantEmpireContext context, IReadOnlyCollection<Settlement> settlements, CancellationToken cancelToken)
    {
        Dictionary<int, string> buildingCodeBySettlementId = settlements
            .Select(settlement => (settlement.Id, Code: SettlementTierRules.For(settlement.Tier)?.StorageBuildingCode))
            .Where(entry => entry.Code is not null)
            .ToDictionary(entry => entry.Id, entry => entry.Code!);

        string[] codes = [.. buildingCodeBySettlementId.Values.Distinct()];

        Dictionary<string, Building> buildingByCode = await context.Buildings
            .AsNoTracking()
            .Where(building => codes.Contains(building.Code))
            .ToDictionaryAsync(building => building.Code, StringComparer.OrdinalIgnoreCase, cancelToken);

        string[] missingCodes = [.. codes.Where(code => buildingByCode.ContainsKey(code) == false)];

        if (missingCodes.Length > 0)
        {
            return Fail($"Storage building(s) not found in the catalogue: {string.Join(", ", missingCodes)}. Run the Buildings database seed from the Entity Setup Tool.");
        }

        int[] settlementIds = [.. buildingCodeBySettlementId.Keys];

        var standing = await context.SettlementBuildings
            .AsNoTracking()
            .Where(standingBuilding => settlementIds.Contains(standingBuilding.SettlementId))
            .Select(standingBuilding => new { standingBuilding.SettlementId, standingBuilding.BuildingId })
            .ToListAsync(cancelToken);

        foreach ((int settlementId, string code) in buildingCodeBySettlementId)
        {
            Building building = buildingByCode[code];

            if (standing.Any(existing => existing.SettlementId == settlementId && existing.BuildingId == building.Id))
            {
                continue;
            }

            context.SettlementBuildings.Add(new SettlementBuilding
            {
                SettlementId = settlementId,
                BuildingId = building.Id,
                BuildPointsProgress = building.BuildPointsRequired,
                HitPoints = building.MaxHitPoints
            });
        }

        return Succeed();
    }

    /// <summary>
    /// Credits each builder's cargo to the Settlement it built, then offers what did not fit to the rest of that Settlement's network.
    /// </summary>
    /// <remarks>
    /// Two credits, because one would level the cargo across the network even where the new bank has room for all of it. The first is saved before the second, which reads
    /// the room left from the database.
    /// </remarks>
    private async Task<ServiceResultBase> BankBuilderCargoAsync(
        AscendantEmpireContext context,
        int playerId,
        IReadOnlyCollection<Settlement> settlements,
        IReadOnlyCollection<BuilderCargo> builderCargo,
        CancellationToken cancelToken)
    {
        Dictionary<int, int> settlementIdByStructureId = settlements.ToDictionary(settlement => settlement.StructureInstanceId, settlement => settlement.Id);

        BuilderCargo[] bankable =
        [
            .. builderCargo
                .Where(cargo => cargo.RawQuantity > 0 && settlementIdByStructureId.ContainsKey(cargo.StructureInstanceId))
                .OrderBy(cargo => cargo.StructureInstanceId)
                .ThenBy(cargo => cargo.AssetId)
        ];

        if (bankable.Length == 0)
        {
            return Succeed();
        }

        var banks = await context.AssetBanks
            .AsNoTracking()
            .Where(bank => bank.PlayerId == playerId && bank.Kind == AssetBankKind.Settlement)
            .Select(bank => new { bank.Id, bank.SettlementId })
            .ToListAsync(cancelToken);

        var ownBankCredits = new List<AssetCredit>(bankable.Length);

        foreach (BuilderCargo cargo in bankable)
        {
            int settlementId = settlementIdByStructureId[cargo.StructureInstanceId];
            int[] otherBankIds = [.. banks.Where(bank => bank.SettlementId != settlementId).Select(bank => bank.Id)];

            ownBankCredits.Add(AssetCredit.AtSettlement(playerId, settlementId, cargo.AssetId, ScaledAmount.FromRaw(cargo.RawQuantity), otherBankIds));
        }

        ServiceResult<IReadOnlyList<AssetCreditPlacement>> ownBankResult = await creditService.CreditAsync(context, ownBankCredits, cancelToken);

        if (ownBankResult.HasSucceeded == false)
        {
            return ownBankResult;
        }

        await context.SaveChangesAsync(cancelToken);

        AssetCredit[] overflowCredits =
        [
            .. ownBankResult.SuccessValue!
                .Where(placement => placement.RawUnplaced > 0)
                .Select(placement => AssetCredit.AtSettlement(playerId, placement.Credit.SettlementId, placement.Credit.AssetId, ScaledAmount.FromRaw(placement.RawUnplaced)))
        ];

        if (overflowCredits.Length == 0)
        {
            return Succeed();
        }

        ServiceResult<IReadOnlyList<AssetCreditPlacement>> overflowResult = await creditService.CreditAsync(context, overflowCredits, cancelToken);

        if (overflowResult.HasSucceeded == false)
        {
            return overflowResult;
        }

        await context.SaveChangesAsync(cancelToken);

        foreach (AssetCreditPlacement lost in overflowResult.SuccessValue!.Where(placement => placement.RawUnplaced > 0))
        {
            logger.LogInformation("Lost {RawUnplaced} (scaled) of Asset Id {AssetId} carried by the builder of Settlement Id {SettlementId}, for want of storage.",
                lost.RawUnplaced, lost.Credit.AssetId, lost.Credit.SettlementId);
        }

        return Succeed();
    }
}
