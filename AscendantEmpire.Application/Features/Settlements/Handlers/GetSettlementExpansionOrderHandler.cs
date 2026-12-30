using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.BackendContracts.Settlements.GetSettlementExpansionOrder;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Settlements.Handlers;

public record GetSettlementExpansionOrderRequest(
    int GameId,
    int PlayerId,
    int SettlementId
) : IRequest<ServiceResult<SettlementExpansionOrder>>;

internal class GetSettlementExpansionOrderRequestValidator : Validator<GetSettlementExpansionOrderRequest>
{
    public GetSettlementExpansionOrderRequestValidator()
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
/// The order one of the Player's finished Settlements expands into its territory, for the Territory page's Expansion Plans.
/// </summary>
/// <remarks>
/// The Settlement's own tile is always first and harvested, whether or not its row exists. A stored tile the Settlement no longer owns is left out and the numbers
/// closed up - see <see cref="ExpansionOrderRules"/>.
/// </remarks>
internal class GetSettlementExpansionOrderHandler(
    ILogger<GetSettlementExpansionOrderHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    ISightDataReader sightDataReader
) : IRequestHandler<GetSettlementExpansionOrderRequest, ServiceResult<SettlementExpansionOrder>>
{
    public async Task<ServiceResult<SettlementExpansionOrder>> Handle(GetSettlementExpansionOrderRequest request, CancellationToken cancelToken)
    {
        var validator = new GetSettlementExpansionOrderRequestValidator();
        ValidationResult validationResult = validator.Validate(request);

        if (validationResult.IsValid == false)
        {
            IEnumerable<string> errors = validationResult.Errors.Select(e => e.ErrorMessage);
            string error = $"Validation failed for {nameof(GetSettlementExpansionOrderRequest)}.";
            logger.LogWarning("{Error} Errors: {Errors}", error, string.Join("; ", errors));

            return ServiceResult<SettlementExpansionOrder>.Fail(errors.Prepend(error));
        }

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        HeldSettlement? settlement = await SettlementExpansionOrderQueries.FindHeldSettlementAsync(context, request.GameId, request.PlayerId, request.SettlementId, cancelToken);

        if (settlement is null)
        {
            logger.LogWarning("Settlement {SettlementId} is not a finished one Player {PlayerId} holds in Game {GameId}", request.SettlementId, request.PlayerId, request.GameId);

            return ServiceResult<SettlementExpansionOrder>.NotFound($"Settlement {request.SettlementId} was not found.");
        }

        CampaignMapGeometry? geometry = await sightDataReader.GetGeometryAsync(context, request.GameId, cancelToken);

        if (geometry is null)
        {
            logger.LogWarning("Game {GameId} was not found while reading Settlement {SettlementId}'s expansion order", request.GameId, request.SettlementId);

            return ServiceResult<SettlementExpansionOrder>.NotFound($"Game Id {request.GameId} was not found.");
        }

        List<ExpansionTileRow> stored = await SettlementExpansionOrderQueries.GetStoredAsync(context, request.SettlementId, cancelToken);
        HashSet<int> territoryTileIds = await SettlementExpansionOrderQueries.GetTerritoryTileIdsAsync(context, request.GameId, request.SettlementId, cancelToken);

        IReadOnlyList<ExpansionTileRow> order = ExpansionOrderRules.Read(settlement.TileId, stored, territoryTileIds);

        return ServiceResult<SettlementExpansionOrder>.Succeed(SettlementExpansionOrderQueries.ToContract(request.SettlementId, settlement.SpareWorkers, order, geometry));
    }
}
