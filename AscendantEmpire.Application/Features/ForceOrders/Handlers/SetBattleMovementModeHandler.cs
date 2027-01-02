using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.ForceOrders.Movement;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Features.Units.Classes;
using AscendantEmpire.Domain.Entities.Battles;
using AscendantEmpire.Domain.Enums.Forces;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.ForceOrders.Handlers;

/// <summary>
/// A request to change how one group travels on the battle map.
/// </summary>
/// <param name="BattleUnitId">Any <see cref="BattleUnit"/> of the group. The rest of the group changes with it.</param>
public record SetBattleMovementModeRequest(int GameId, int PlayerId, int BattleUnitId, MovementMode MovementMode) : IRequest<ServiceResultBase>;

internal class SetBattleMovementModeRequestValidator : Validator<SetBattleMovementModeRequest>
{
    public SetBattleMovementModeRequestValidator()
    {
        RuleFor(x => x.GameId)
            .GreaterThan(0).WithMessage("Game Id is required.");

        RuleFor(x => x.PlayerId)
            .GreaterThan(0).WithMessage("Player Id is required.");

        RuleFor(x => x.BattleUnitId)
            .GreaterThan(0).WithMessage("The force to change is required.");

        RuleFor(x => x.MovementMode)
            .IsInEnum().WithMessage("Movement Mode is not one that exists.");
    }
}

/// <summary>
/// Changes the Movement Mode of one deployed group, leaving its Command and the Command's other groups as they are.
/// </summary>
internal class SetBattleMovementModeHandler(ILogger<SetBattleMovementModeHandler> logger, IDbContextFactory<AscendantEmpireContext> dbFactory)
    : IRequestHandler<SetBattleMovementModeRequest, ServiceResultBase>
{
    public async Task<ServiceResultBase> Handle(SetBattleMovementModeRequest request, CancellationToken cancelToken)
    {
        ValidationResult validationResult = new SetBattleMovementModeRequestValidator().Validate(request);

        if (!validationResult.IsValid)
        {
            return Refuse(request, [.. validationResult.Errors.Select(e => e.ErrorMessage)]);
        }

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        BattleUnit? piece = await context.BattleUnits
            .Include(piece => piece.UnitInstance)
            .SingleOrDefaultAsync(piece => piece.Id == request.BattleUnitId && piece.UnitInstance.GameId == request.GameId, cancelToken);

        if (piece is null)
        {
            logger.LogWarning("Battle Unit Id {BattleUnitId} was not found in Game Id {GameId}.", request.BattleUnitId, request.GameId);

            return NotFound("This force is no longer in the battle.");
        }

        if (piece.UnitInstance.PlayerId != request.PlayerId)
        {
            logger.LogWarning("Player Id {PlayerId} tried to change the movement mode of Battle Unit Id {BattleUnitId}, which belongs to Player Id {OwnerPlayerId}.",
                request.PlayerId, piece.Id, piece.UnitInstance.PlayerId);

            return new ServiceResultBase { StatusCode = ServiceResultStatus.Forbidden, Errors = ["This force does not belong to you."] };
        }

        if (piece.BattleMapTileId is null)
        {
            return Refuse(request, ["This force has not been deployed yet."]);
        }

        if (piece.HealthyCount + piece.InjuredCount <= 0)
        {
            return Refuse(request, ["This force has no troops left."]);
        }

        // Read before the group, so that a split or step made after this point changes its RowVersion and fails the save below.
        Battle battle = await context.Battles.SingleAsync(battle => battle.Id == piece.BattleId, cancelToken);

        if (await BattleTurnQueueQuery.IsTakingTurnAsync(context, request.GameId, request.PlayerId, battle.Id, cancelToken) == false)
        {
            return Refuse(request, ["You can only change a movement mode during your own battle turn."]);
        }

        List<BattleUnit> members = await BattleGroupQuery.GetGroupAsync(context, piece, cancelToken);

        if (request.MovementMode == MovementMode.Stealth
            && await StealthRefusalQuery.GetRefusalAsync(context, members.Select(member => member.UnitInstance.UnitTemplateId), cancelToken) is string refusal)
        {
            return Refuse(request, [refusal]);
        }

        foreach (BattleUnit member in members)
        {
            member.MovementMode = request.MovementMode;
        }

        battle.UpdatedAt = DateTimeOffset.UtcNow;

        try
        {
            await context.SaveChangesAsync(cancelToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Refuse(request, ["The battle has changed since you gave this order, so the movement mode was not changed. Try again."]);
        }

        logger.LogInformation("Player Id {PlayerId} set the group of Battle Unit Id {BattleUnitId} to Movement Mode {MovementMode} in Battle Id {BattleId}.",
            request.PlayerId, piece.Id, request.MovementMode, battle.Id);

        return SuccessNoContent();
    }

    private ServiceResultBase Refuse(SetBattleMovementModeRequest request, string[] errors)
    {
        logger.LogWarning("Movement Mode {MovementMode} for Battle Unit Id {BattleUnitId} of Player Id {PlayerId} was refused: {Reasons}",
            request.MovementMode, request.BattleUnitId, request.PlayerId, string.Join("; ", errors));

        return Fail(errors);
    }
}
