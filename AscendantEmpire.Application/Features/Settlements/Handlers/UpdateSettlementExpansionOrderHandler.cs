using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.BackendContracts.CampaignMaps;
using AscendantEmpire.BackendContracts.Settlements.GetSettlementExpansionOrder;
using AscendantEmpire.BackendContracts.Settlements.UpdateSettlementExpansionOrder;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

using ExpansionTileEntity = AscendantEmpire.Domain.Entities.Settlements.SettlementExpansionTile;

namespace AscendantEmpire.Application.Features.Settlements.Handlers;

public record UpdateSettlementExpansionOrderRequest(
    int GameId,
    int PlayerId,
    int SettlementId,
    IReadOnlyCollection<ExpansionTileCoord> Tiles,
    IReadOnlyCollection<ExpansionTileCoord> ExcludedTiles
) : IRequest<ServiceResult<SettlementExpansionOrder>>;

internal class UpdateSettlementExpansionOrderRequestValidator : Validator<UpdateSettlementExpansionOrderRequest>
{
    public UpdateSettlementExpansionOrderRequestValidator()
    {
        RuleFor(x => x.GameId)
            .GreaterThan(0).WithMessage("Game Id is required.");

        RuleFor(x => x.PlayerId)
            .GreaterThan(0).WithMessage("Player Id is required.");

        RuleFor(x => x.SettlementId)
            .GreaterThan(0).WithMessage("Settlement Id is required.");

        RuleFor(x => x.Tiles)
            .NotNull().WithMessage("The list of tiles is required; send an empty one to keep only the settlement's own tile.");

        RuleFor(x => x.ExcludedTiles)
            .NotNull().WithMessage("The list of excluded tiles is required; send an empty one to exclude none.");
    }
}

/// <summary>
/// Replaces the order one of the Player's finished Settlements expands into its territory, and returns it as the read would.
/// </summary>
/// <remarks>
/// <para>
/// The lists are the player's tiles after the Settlement's own, which is always first, and the tiles never to be worked. Only coordinates are taken: a tile already
/// stored keeps its status wherever it moves, a new one is planned, and one in neither list is left to the game - see <see cref="ExpansionOrderRules"/>.
/// </para>
/// <para>A save with any bad tile is refused whole, naming every one, and nothing is written.</para>
/// </remarks>
internal class UpdateSettlementExpansionOrderHandler(
    ILogger<UpdateSettlementExpansionOrderHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    ISightDataReader sightDataReader
) : IRequestHandler<UpdateSettlementExpansionOrderRequest, ServiceResult<SettlementExpansionOrder>>
{
    public async Task<ServiceResult<SettlementExpansionOrder>> Handle(UpdateSettlementExpansionOrderRequest request, CancellationToken cancelToken)
    {
        var validator = new UpdateSettlementExpansionOrderRequestValidator();
        ValidationResult validationResult = validator.Validate(request);

        if (validationResult.IsValid == false)
        {
            IEnumerable<string> errors = validationResult.Errors.Select(e => e.ErrorMessage);
            string error = $"Validation failed for {nameof(UpdateSettlementExpansionOrderRequest)}.";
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
            logger.LogWarning("Game {GameId} was not found while saving Settlement {SettlementId}'s expansion order", request.GameId, request.SettlementId);

            return ServiceResult<SettlementExpansionOrder>.NotFound($"Game Id {request.GameId} was not found.");
        }

        List<ExpansionTileRow> stored = await SettlementExpansionOrderQueries.GetStoredAsync(context, request.SettlementId, cancelToken);
        HashSet<int> territoryTileIds = await SettlementExpansionOrderQueries.GetTerritoryTileIdsAsync(context, request.GameId, request.SettlementId, cancelToken);

        ExpansionTileRequest[] requested = [.. request.Tiles.Select(tile => new ExpansionTileRequest(tile.X, tile.Y, ResolveTileId(geometry, tile)))];
        ExpansionTileRequest[] excluded = [.. request.ExcludedTiles.Select(tile => new ExpansionTileRequest(tile.X, tile.Y, ResolveTileId(geometry, tile)))];

        ServiceResult<IReadOnlyList<ExpansionTileRow>> replaced = ExpansionOrderRules.Replace(settlement.TileId, requested, excluded, stored, territoryTileIds);

        if (replaced.HasSucceeded == false)
        {
            const string ERROR = "The expansion order could not be saved.";
            logger.LogWarning("Refused Settlement {SettlementId}'s expansion order for Player {PlayerId}: {Errors}", request.SettlementId, request.PlayerId, string.Join("; ", replaced.Errors));

            return ServiceResult<SettlementExpansionOrder>.Fail(replaced.Errors.Prepend(ERROR));
        }

        context.SettlementExpansionTiles.RemoveRange(await context.SettlementExpansionTiles.Where(tile => tile.SettlementId == request.SettlementId).ToListAsync(cancelToken));

        context.SettlementExpansionTiles.AddRange(replaced.SuccessValue!.Select(row => new ExpansionTileEntity
        {
            SettlementId = request.SettlementId,
            CampaignMapId = row.CampaignMapId,
            ExpansionOrder = row.ExpansionOrder,
            Status = row.Status,
            Selection = row.Selection
        }));

        try
        {
            await context.SaveChangesAsync(cancelToken);
        }
        catch (DbUpdateException exception)
        {
            // Another save of the same order got there first: its rows were already gone, or its new ones now hold the numbers.
            logger.LogWarning(exception, "Settlement {SettlementId}'s expansion order was saved by another request at the same time", request.SettlementId);

            return ServiceResult<SettlementExpansionOrder>.Conflict("The expansion order was changed by another save at the same time. Reload it and try again.");
        }

        return ServiceResult<SettlementExpansionOrder>.Succeed(SettlementExpansionOrderQueries.ToContract(request.SettlementId, settlement.SpareWorkers, replaced.SuccessValue!, geometry));
    }

    /// <summary>The tile at a coordinate, or <see langword="null"/> where the coordinate is off the map.</summary>
    private static int? ResolveTileId(CampaignMapGeometry geometry, ExpansionTileCoord tile)
    {
        if (tile.X < 0 || tile.X >= geometry.Width || tile.Y < 0 || tile.Y >= geometry.Height)
        {
            return null;
        }

        return geometry.GetCampaignMapId(new Coord(tile.X, tile.Y));
    }
}
