using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Battles.Classes;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Domain.Entities.Battles;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Battle;
using AscendantEmpire.Domain.Enums.Turns;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.ForceOrders.Handlers;

/// <summary>
/// A request to put a Command, one of its groups or a lone Unit onto the battle map.
/// </summary>
/// <param name="BattleUnitIds">Every <see cref="BattleUnit"/> waiting in the group.</param>
public record DeployForceRequest(int GameId, int PlayerId, IReadOnlyCollection<int> BattleUnitIds, int X, int Y) : IRequest<ServiceResultBase>;

internal class DeployForceRequestValidator : Validator<DeployForceRequest>
{
    public DeployForceRequestValidator()
    {
        RuleFor(x => x.GameId)
            .GreaterThan(0).WithMessage("Game Id is required.");

        RuleFor(x => x.PlayerId)
            .GreaterThan(0).WithMessage("Player Id is required.");

        RuleFor(x => x.BattleUnitIds)
            .NotEmpty().WithMessage("The units to deploy are required.");
    }
}

/// <summary>
/// Puts one group onto a free tile of its deployment area, for good.
/// </summary>
/// <remarks>
/// It costs no movement and no <c>ForceOrder</c> is recorded. See "Deploying" in <c>docs/design/battlefield-maps.md</c>.
/// </remarks>
internal class DeployForceHandler(ILogger<DeployForceHandler> logger, IDbContextFactory<AscendantEmpireContext> dbFactory) : IRequestHandler<DeployForceRequest, ServiceResultBase>
{
    public async Task<ServiceResultBase> Handle(DeployForceRequest request, CancellationToken cancelToken)
    {
        ValidationResult validationResult = new DeployForceRequestValidator().Validate(request);

        if (!validationResult.IsValid)
        {
            return Refuse(request, [.. validationResult.Errors.Select(e => e.ErrorMessage)]);
        }

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        int[] battleUnitIds = [.. request.BattleUnitIds.Distinct()];

        List<BattleUnit> pieces = await context.BattleUnits
            .Include(piece => piece.UnitInstance)
            .Where(piece => piece.UnitInstance.GameId == request.GameId && battleUnitIds.Contains(piece.Id))
            .OrderBy(piece => piece.Id)
            .ToListAsync(cancelToken);

        if (pieces.Count != battleUnitIds.Length)
        {
            string missingIds = string.Join(", ", battleUnitIds.Except(pieces.Select(piece => piece.Id)));
            logger.LogWarning("Battle Unit Ids {BattleUnitIds} were not found in Game Id {GameId}.", missingIds, request.GameId);

            return NotFound("This force has changed since you gave this order, so it was not deployed.");
        }

        if (pieces.Find(piece => piece.UnitInstance.PlayerId != request.PlayerId) is BattleUnit otherPlayersPiece)
        {
            logger.LogWarning("Player Id {PlayerId} tried to deploy Battle Unit Id {BattleUnitId}, which belongs to Player Id {OwnerPlayerId}.",
                request.PlayerId, otherPlayersPiece.Id, otherPlayersPiece.UnitInstance.PlayerId);

            return new ServiceResultBase { StatusCode = ServiceResultStatus.Forbidden, Errors = ["This force does not belong to you."] };
        }

        if (pieces.Exists(piece => piece.BattleMapTileId != null))
        {
            return Refuse(request, ["This force is already on the battle map."]);
        }

        // Read before the tile is checked, so that anything deployed after this point changes its RowVersion and fails the save below.
        int battleId = pieces[0].BattleId;
        Battle battle = await context.Battles.SingleAsync(battle => battle.Id == battleId, cancelToken);

        if (await IsWholeGroupAsync(context, pieces, cancelToken) == false)
        {
            return Refuse(request, ["A group can only be deployed whole, and by itself."]);
        }

        bool isPlayersTurn = await BattleTurnQueueQuery.OpenForPlayer(context, request.GameId, request.PlayerId)
            .Where(queue => queue.BattleId == battleId)
            .SelectMany(queue => queue.TurnQueueParticipants)
            .AnyAsync(participant => participant.PlayerId == request.PlayerId && participant.IsActiveInLane && participant.Status == TurnQueueParticipantStatus.TakingTurn, cancelToken);

        if (isPlayersTurn == false)
        {
            return Refuse(request, ["You can only deploy during your own battle turn."]);
        }

        int mapSize = await context.GameIndex.Where(game => game.Id == request.GameId).Select(game => game.BattleMapSize).SingleAsync(cancelToken);
        BattleDeploymentArea? area = pieces[0].UnitInstance.DeploymentArea;

        if (area is null || BattleDeploymentAreaRules.Contains(area.Value, mapSize, request.X, request.Y) == false)
        {
            return Refuse(request, ["This force can only be placed in its own deployment area."]);
        }

        int? tileId = await context.BattleMap
            .Where(tile => tile.Index!.CampaignMapId == battle.CampaignMapTileId && tile.XCoord == request.X && tile.YCoord == request.Y)
            .Select(tile => (int?)tile.Id)
            .SingleOrDefaultAsync(cancelToken);

        if (tileId is null)
        {
            return Refuse(request, ["That tile is not on the battle map."]);
        }

        bool isOccupied = await context.BattleUnits.AnyAsync(piece => piece.BattleId == battleId && piece.BattleMapTileId == tileId && piece.HealthyCount + piece.InjuredCount > 0, cancelToken);

        if (isOccupied)
        {
            return Refuse(request, ["Another force is already on that tile."]);
        }

        foreach (BattleUnit piece in pieces)
        {
            piece.BattleMapTileId = tileId;
        }

        battle.UpdatedAt = DateTimeOffset.UtcNow;

        try
        {
            await context.SaveChangesAsync(cancelToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Refuse(request, ["The battle has changed since you gave this order, so the force was not deployed. Try again."]);
        }

        logger.LogInformation("Player Id {PlayerId} deployed Battle Unit Ids {BattleUnitIds} to ({X}, {Y}) in Battle Id {BattleId}.",
            request.PlayerId, string.Join(", ", battleUnitIds), request.X, request.Y, battleId);

        return SuccessNoContent();
    }

    /// <summary>Whether the pieces are everything one group still has waiting, and nothing else.</summary>
    private static async Task<bool> IsWholeGroupAsync(AscendantEmpireContext context, List<BattleUnit> pieces, CancellationToken cancelToken)
    {
        BattleUnit first = pieces[0];
        UnitInstance firstUnit = first.UnitInstance;

        List<int> groupIds = await context.BattleUnits
            .Where(piece => piece.BattleId == first.BattleId && piece.BattleGroupNumber == first.BattleGroupNumber)
            .Where(piece => firstUnit.CommandId == null ? piece.UnitInstanceId == firstUnit.Id : piece.UnitInstance.CommandId == firstUnit.CommandId)
            .Where(piece => piece.BattleMapTileId == null && piece.HealthyCount + piece.InjuredCount > 0)
            .Select(piece => piece.Id)
            .ToListAsync(cancelToken);

        return groupIds.ToHashSet().SetEquals(pieces.Select(piece => piece.Id));
    }

    private ServiceResultBase Refuse(DeployForceRequest request, string[] errors)
    {
        logger.LogWarning("Deploying Battle Unit Ids {BattleUnitIds} for Player Id {PlayerId} was refused: {Reasons}", string.Join(", ", request.BattleUnitIds ?? []), request.PlayerId, string.Join("; ", errors));

        return Fail(errors);
    }
}
