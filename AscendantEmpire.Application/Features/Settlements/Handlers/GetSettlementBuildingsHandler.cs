using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.Settlements.GetSettlementBuildings;
using AscendantEmpire.Domain.Entities.Settlements;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Settlements.Handlers;

public record GetSettlementBuildingsRequest(
    int GameId,
    int PlayerId,
    int SettlementId
) : IRequest<ServiceResult<SettlementBuildings>>;

internal class GetSettlementBuildingsRequestValidator : Validator<GetSettlementBuildingsRequest>
{
    public GetSettlementBuildingsRequestValidator()
    {
        RuleFor(x => x.GameId)
            .GreaterThan(0).WithMessage("Game Id is required.");

        RuleFor(x => x.PlayerId)
            .GreaterThan(0).WithMessage("Player Id is required.");

        RuleFor(x => x.SettlementId)
            .GreaterThan(0).WithMessage("Settlement Id is required.");
    }
}

/// <summary>
/// The buildings standing in one of the Player's Settlements, grouped by type, for the Settlement Manager's Buildings page.
/// </summary>
/// <remarks>
/// A Settlement the Player does not hold, or one that has been razed, is reported as not found, so the endpoint cannot be used to learn where a rival's Settlements are.
/// </remarks>
internal class GetSettlementBuildingsHandler(
    ILogger<GetSettlementBuildingsHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory
) : IRequestHandler<GetSettlementBuildingsRequest, ServiceResult<SettlementBuildings>>
{
    public async Task<ServiceResult<SettlementBuildings>> Handle(GetSettlementBuildingsRequest request, CancellationToken cancelToken)
    {
        var validator = new GetSettlementBuildingsRequestValidator();
        ValidationResult validationResult = validator.Validate(request);

        if (validationResult.IsValid == false)
        {
            IEnumerable<string> errors = validationResult.Errors.Select(e => e.ErrorMessage);
            string error = $"Validation failed for {nameof(GetSettlementBuildingsRequest)}.";
            logger.LogWarning("{Error} Errors: {Errors}", error, string.Join("; ", errors));

            return ServiceResult<SettlementBuildings>.Fail(errors.Prepend(error));
        }

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        IQueryable<Settlement> heldSettlements = context.Settlements
            .AsNoTracking()
            .Where(settlement => settlement.GameId == request.GameId)
            .Where(settlement => settlement.StructureInstance.OwnedByPlayerId == request.PlayerId && settlement.StructureInstance.RemovedOnTurnId == null);

        var settlement = await heldSettlements
            .Where(held => held.Id == request.SettlementId)
            .Select(held => new { held.Tier })
            .FirstOrDefaultAsync(cancelToken);

        if (settlement is null)
        {
            logger.LogWarning("Settlement {SettlementId} is not one Player {PlayerId} holds in Game {GameId}", request.SettlementId, request.PlayerId, request.GameId);

            return ServiceResult<SettlementBuildings>.NotFound($"Settlement {request.SettlementId} was not found.");
        }

        if (SettlementTierRules.TryGetConstructionCapacity(settlement.Tier, out int maxFootprint) == false)
        {
            logger.LogWarning("No construction capacity is authored for tier {Tier}, so Settlement {SettlementId} reports none", settlement.Tier, request.SettlementId);
        }

        List<SettlementBuilding> standing = await context.SettlementBuildings
            .AsNoTracking()
            .Include(instance => instance.Building)
            .Where(instance => instance.SettlementId == request.SettlementId)
            .OrderBy(instance => instance.Id)
            .ToListAsync(cancelToken);

        Dictionary<int, int?> upgradesFromByBuildingId = await context.Buildings
            .AsNoTracking()
            .ToDictionaryAsync(building => building.Id, building => building.UpgradesFromBuildingId, cancelToken);

        Dictionary<int, int> numberInGameByBuildingId = await context.SettlementBuildings
            .AsNoTracking()
            .Where(instance => heldSettlements.Any(held => held.Id == instance.SettlementId))
            .GroupBy(instance => instance.BuildingId)
            .Select(instances => new { BuildingId = instances.Key, Count = instances.Count() })
            .ToDictionaryAsync(row => row.BuildingId, row => row.Count, cancelToken);

        Dictionary<int, int> numberInSettlementByLine = standing
            .GroupBy(instance => FindFirstStep(instance.BuildingId, upgradesFromByBuildingId))
            .ToDictionary(line => line.Key, line => line.Count());

        HashSet<int> upgradableBuildingIds = [.. upgradesFromByBuildingId.Values.OfType<int>()];

        return ServiceResult<SettlementBuildings>.Succeed(new SettlementBuildings
        {
            SettlementId = request.SettlementId,
            MaxFootprint = maxFootprint,
            CurrentFootprint = standing.Sum(instance => instance.Building.Footprint),
            Buildings = [.. standing
                .GroupBy(instance => instance.BuildingId)
                .Select(instances => ToBuildingType(
                    building: instances.First().Building,
                    instances: instances,
                    doesAnUpgradeExist: upgradableBuildingIds.Contains(instances.Key),
                    numberInSettlement: numberInSettlementByLine[FindFirstStep(instances.Key, upgradesFromByBuildingId)],
                    numberInGame: numberInGameByBuildingId.GetValueOrDefault(instances.Key)))
                .OrderBy(type => type.Name)
                .ThenBy(type => type.BuildingId)]
        });
    }

    /// <summary>
    /// The first step of a building's upgrade line, which every branch of the line shares.
    /// </summary>
    /// <remarks>Always ends, because the catalogue upsert refuses a path that loops.</remarks>
    private static int FindFirstStep(int buildingId, Dictionary<int, int?> upgradesFromByBuildingId)
    {
        int firstStep = buildingId;

        while (upgradesFromByBuildingId[firstStep] is int previousStep)
        {
            firstStep = previousStep;
        }

        return firstStep;
    }

    private static SettlementBuildingType ToBuildingType(
        Building building,
        IEnumerable<SettlementBuilding> instances,
        bool doesAnUpgradeExist,
        int numberInSettlement,
        int numberInGame)
    {
        return new SettlementBuildingType
        {
            BuildingId = building.Id,
            Name = building.DisplayName,
            Description = building.Description,
            ImagePath = building.ImagePath,
            Footprint = building.Footprint,
            MaxBuildPoints = ScaledAmount.FromRaw(building.BuildPointsRequired).ToDecimal(),
            MaxHitPoints = ScaledAmount.FromRaw(building.MaxHitPoints).ToDecimal(),
            DoesAnUpgradeExist = doesAnUpgradeExist,
            NumberInSettlement = numberInSettlement,
            MaxNumberInSettlement = building.CoExistInSettlement,
            NumberInGame = numberInGame,
            MaxNumberInGame = building.CoExistInEmpire,
            Instances = [.. instances.Select(instance => new SettlementBuildingInstance
            {
                Id = instance.Id,
                CurrentBuildPoints = ScaledAmount.FromRaw(instance.BuildPointsProgress).ToDecimal(),
                CurrentHitPoints = ScaledAmount.FromRaw(instance.HitPoints).ToDecimal(),
                IsAtMaxBuildPoints = instance.BuildPointsProgress >= building.BuildPointsRequired,
                IsAtMaxHealth = instance.HitPoints >= building.MaxHitPoints
            })]
        };
    }
}
