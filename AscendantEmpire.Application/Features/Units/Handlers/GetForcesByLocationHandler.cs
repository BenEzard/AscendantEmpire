using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Structures.Services;
using AscendantEmpire.Application.Features.Units.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.CampaignMaps.GetPlayerCampaignMap;
using AscendantEmpire.BackendContracts.Units.GetPlayerForces;
using AscendantEmpire.Domain.Enums;
using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.Domain.Enums.Settlements;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Units.Handlers;

public record GetForcesByLocationRequest(
    int GameId,
    IEnumerable<int> CampaignMapTileIds,
    bool IncludeBattleMapForces = false
) : IRequest<ServiceResult<IReadOnlyCollection<PlayerForce>>>;

internal class GetForcesByLocationRequestValidator : Validator<GetForcesByLocationRequest>
{
    public GetForcesByLocationRequestValidator()
    {
        RuleFor(x => x.GameId)
            .GreaterThan(0).WithMessage("Game Id is required.");

        RuleFor(x => x.CampaignMapTileIds)
            .NotNull().WithMessage("At least one Campaign Map Tile Id is required.")
            .Must(ids => ids != null && ids.Any()).WithMessage("At least one Campaign Map Tile Id is required.");

        RuleForEach(x => x.CampaignMapTileIds)
            .GreaterThan(0).WithMessage("Campaign Map Tile Ids must be greater than 0.");

    }
}

internal class GetForcesByLocationHandler(
    ILogger<GetForcesByLocationHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory
) : IRequestHandler<GetForcesByLocationRequest, ServiceResult<IReadOnlyCollection<PlayerForce>>>
{
    public async Task<ServiceResult<IReadOnlyCollection<PlayerForce>>> Handle(GetForcesByLocationRequest request, CancellationToken cancelToken)
    {
        // Validate the request object
        var validator = new GetForcesByLocationRequestValidator();
        if (validator.Validate(request) is not { IsValid: true })
        {
            var errors = validator.Validate(request).Errors.Select(e => e.ErrorMessage);
            string error = $"Validation failed for {nameof(GetForcesByLocationRequest)}.";
            logger.LogWarning("{Error} Errors: {Errors}", error, string.Join("; ", errors));
            return ServiceResult<IReadOnlyCollection<PlayerForce>>.Fail(errors.Prepend(error));
        }

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        var rows = await context.UnitInstances
            .Where(pu => pu.GameId == request.GameId)
            .Where(pu => pu.HealthyCount + pu.InjuredCount > 0) // Only include Forces that are alive
            .Where(pu => request.CampaignMapTileIds.Contains(pu.CampaignMapTileId))
            .Where(pu => request.IncludeBattleMapForces || pu.BattleId == null)
            .Select(pu => new
            {
                Force = new PlayerForce
                {
                    UnitInstanceId = pu.Id,
                    RecordType = RecordType.Unit,
                    CommandId = pu.CommandId,
                    PlayerId = pu.PlayerId,
                    CampaignMapTileId = pu.CampaignMapTileId,
                    CampaignXCoord = pu.CampaignMap.XCoord,
                    CampaignYCoord = pu.CampaignMap.YCoord,
                    SightRange = (int)(pu.UnitTemplate.Compiled!.TotalSight / ScaledAmount.Scale),
                    MapImagePath = pu.UnitTemplate.Compiled!.MapImagePath,
                    HealthyTroops = pu.HealthyCount,
                    InjuredTroops = pu.InjuredCount,
                    InitialStrength = pu.InitialStrength,
                    UnitTemplateId = pu.UnitTemplateId,
                    HasCampaignMovementRemaining = pu.CampaignMovementRemaining > 0,
                    CampaignMovementRemaining = pu.CampaignMovementRemaining / (decimal)ScaledAmount.Scale,
                    CampaignMovementPoints = pu.UnitTemplate.Compiled!.CampaignMovementPoints / (decimal)ScaledAmount.Scale,
                    MovementMode = pu.BuildingStructureInstanceId == null ? pu.Command.MovementMode : MovementMode.Unafraid
                },
                CommandName = pu.Command!.Name,
                TemplateName = pu.UnitTemplate.Compiled!.DisplayName,
                pu.UnitTemplate.Compiled!.OrganisationTag!.LeadershipModel,
                Construction = pu.BuildingStructureInstance == null
                    ? null
                    : new ConstructionRow
                    {
                        StructureInstanceId = pu.BuildingStructureInstance.Id,
                        Tier = context.Settlements
                            .Where(settlement => settlement.StructureInstanceId == pu.BuildingStructureInstanceId)
                            .Select(settlement => (SettlementTier?)settlement.Tier)
                            .FirstOrDefault(),
                        ProgressRaw = pu.BuildingStructureInstance.BuildPointsProgress,
                        RequiredRaw = pu.BuildingStructureInstance.Structure.BuildPointsRequired,
                        PowerRaw = pu.UnitTemplate.Compiled!.Power,
                        HealthyCount = pu.HealthyCount,
                        MovementRemainingRaw = pu.CampaignMovementRemaining,
                        MovementPointsRaw = pu.UnitTemplate.Compiled!.CampaignMovementPoints
                    }
            })
            .ToListAsync(cancelToken);

        // A Command's Units all stand on one tile, so every one of them has been read.
        foreach (var force in rows.GroupBy(row => row.Force.CommandId))
        {
            int unitCount = force.Count();

            foreach (var row in force)
            {
                row.Force.ForceName = ForceNaming.Describe(row.CommandName, unitCount, row.TemplateName, row.LeadershipModel);
                row.Force.Building = DescribeBuilding(row.Construction);
            }
        }

        List<PlayerForce> forces = [.. rows.Select(row => row.Force)];

        logger.LogInformation("Retrieved {Count} Forces for Game Id: {GameId} and Campaign Map Tile Ids: {CampaignMapTileIds}.", forces.Count, request.GameId, string.Join(", ", request.CampaignMapTileIds));

        return ServiceResult<IReadOnlyCollection<PlayerForce>>.Succeed(forces);
    }

    /// <summary>
    /// Describes the Settlement a Force is building, or null when it is building none.
    /// </summary>
    /// <remarks>
    /// The rate is worked out from the Force as it stands rather than read from <c>StructureInstance.BuildPointsPerTurn</c>, which is only brought up to date at the end
    /// of a Turn and so would still be quoting the founding Turn's part-spent movement on the Turn after it.
    /// </remarks>
    private static ForceBuildingProgress? DescribeBuilding(ConstructionRow? construction)
    {
        if (construction is not { Tier: SettlementTier tier })
        {
            return null;
        }

        long rateRaw = ConstructionRateCalculator.CalculateBuildPointsPerTurn(
            bodyPowerRaw: construction.PowerRaw,
            healthyCount: construction.HealthyCount,
            campaignMovementRemainingRaw: construction.MovementRemainingRaw,
            campaignMovementPointsRaw: construction.MovementPointsRaw);

        return new ForceBuildingProgress
        {
            StructureInstanceId = construction.StructureInstanceId,
            Tier = tier,
            BuildPointsProgress = ScaledAmount.FromRaw(construction.ProgressRaw).ToDecimal(),
            BuildPointsRequired = ScaledAmount.FromRaw(construction.RequiredRaw).ToDecimal(),
            BuildPointsPerTurn = ScaledAmount.FromRaw(rateRaw).ToDecimal(),
            TurnsToComplete = ConstructionRateCalculator.EstimateTurnsToComplete(
                buildPointsRemainingRaw: construction.RequiredRaw - construction.ProgressRaw,
                bodyPowerRaw: construction.PowerRaw,
                healthyCount: construction.HealthyCount,
                campaignMovementRemainingRaw: construction.MovementRemainingRaw,
                campaignMovementPointsRaw: construction.MovementPointsRaw)
        };
    }

    /// <summary>
    /// What a builder's progress is worked out from, all raw Scale-1,000. The tier is null when the Structure is nobody's Settlement.
    /// </summary>
    private sealed record ConstructionRow
    {
        public required int StructureInstanceId { get; init; }
        public required SettlementTier? Tier { get; init; }
        public required long ProgressRaw { get; init; }
        public required long RequiredRaw { get; init; }
        public required long PowerRaw { get; init; }
        public required int HealthyCount { get; init; }
        public required long MovementRemainingRaw { get; init; }
        public required long MovementPointsRaw { get; init; }
    }
}
