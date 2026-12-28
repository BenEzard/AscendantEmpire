using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Battles.Services;
using AscendantEmpire.Application.Features.Game.Handlers;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.BackendContracts.ForceOrders.InitiateBattle;
using AscendantEmpire.BackendContracts.Games.GetGameContext;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Maps;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.ForceOrders.Handlers;

/// <summary>
/// A request to attack the enemies sharing a tile with the given Forces.
/// </summary>
public record InitiateBattleRequest(
    int GameId,
    int PlayerId,
    IReadOnlyCollection<int> UnitInstanceIds
) : IRequest<ServiceResult<InitiateBattleResult>>;

internal class InitiateBattleRequestValidator : Validator<InitiateBattleRequest>
{
    public InitiateBattleRequestValidator()
    {
        RuleFor(x => x.GameId)
            .GreaterThan(0).WithMessage("Game Id is required.");

        RuleFor(x => x.PlayerId)
            .GreaterThan(0).WithMessage("Player Id is required.");
    }
}

/// <summary>
/// Starts a Battle on the tile the Forces stand on, with every enemy there defending.
/// </summary>
/// <remarks>
/// <para>
/// The Player must have spotted at least one enemy on the tile, but every enemy there then defends, hidden ones included. A tile holding only hidden enemies is refused in the same words as an
/// empty one, so the refusal gives nobody away. Being spotted by the enemy changes nothing, as every battle is a Player's choice.
/// </para>
/// <para>
/// The attack costs no movement, since the Forces are already on the tile. <see cref="IBattleEngagementService"/> saves, so nothing is saved here.
/// </para>
/// </remarks>
internal class InitiateBattleHandler(
    ILogger<InitiateBattleHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    IMediator mediator,
    IOwnCampaignTurnService ownCampaignTurnService,
    ISpottedForceReader spottedForceReader,
    IBattleEntryDirectionReader battleEntryDirectionReader,
    IBattleEngagementService battleEngagementService
) : IRequestHandler<InitiateBattleRequest, ServiceResult<InitiateBattleResult>>
{
    public async Task<ServiceResult<InitiateBattleResult>> Handle(InitiateBattleRequest request, CancellationToken cancelToken)
    {
        var validator = new InitiateBattleRequestValidator();
        ValidationResult validationResult = validator.Validate(request);

        if (!validationResult.IsValid)
        {
            IEnumerable<string> errors = validationResult.Errors.Select(e => e.ErrorMessage);
            logger.LogWarning("Validation failed for {Request}. Errors: {Errors}", nameof(InitiateBattleRequest), string.Join("; ", errors));

            return ServiceResult<InitiateBattleResult>.Fail(errors.Prepend($"Validation failed for {nameof(InitiateBattleRequest)}."));
        }

        int[] unitInstanceIds = [.. (request.UnitInstanceIds ?? []).Distinct()];

        if (unitInstanceIds.Length == 0)
        {
            return ServiceResult<InitiateBattleResult>.Fail("Select at least one force to attack with.");
        }

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        // Tracked, because the Battle and each deployment area are written onto them.
        List<UnitInstance> attackers = await context.UnitInstances
            .Where(unit => unit.GameId == request.GameId && unitInstanceIds.Contains(unit.Id))
            .OrderBy(unit => unit.Id)
            .ToListAsync(cancelToken);

        ServiceResult<InitiateBattleResult>? ownershipRefusal = ValidateOwnership(request, unitInstanceIds, attackers);

        if (ownershipRefusal is not null)
        {
            return ownershipRefusal;
        }

        ServiceResult<OwnCampaignTurn> turnResult = await ownCampaignTurnService.GetOwnCampaignTurnAsync(request.GameId, request.PlayerId, "start a battle", cancelToken);

        if (turnResult.HasSucceeded == false || turnResult.SuccessValue is null)
        {
            return new ServiceResult<InitiateBattleResult> { StatusCode = turnResult.StatusCode, Errors = turnResult.Errors };
        }

        string? refusal = DescribeWhyTheyCannotAttack(attackers);

        if (refusal is not null)
        {
            logger.LogInformation("Player Id {PlayerId} could not attack with Unit Instance Ids {UnitInstanceIds}: {Refusal}", request.PlayerId, string.Join(", ", unitInstanceIds), refusal);

            return ServiceResult<InitiateBattleResult>.Fail(refusal);
        }

        int campaignMapTileId = attackers[0].CampaignMapTileId;

        bool isBattleUnderWay = await context.Battles
            .AsNoTracking()
            .AnyAsync(battle => battle.GameId == request.GameId && battle.CampaignMapTileId == campaignMapTileId && battle.ConcludedAtRoundNumber == null, cancelToken);

        if (isBattleUnderWay)
        {
            return ServiceResult<InitiateBattleResult>.Fail("A battle is already under way here.");
        }

        IReadOnlyCollection<UnitInstance> defenders = await spottedForceReader.GetDefendersOnTileAsync(context, request.GameId, request.PlayerId, campaignMapTileId, cancelToken);

        if (defenders.Count == 0)
        {
            return ServiceResult<InitiateBattleResult>.Fail("There is no enemy here to attack.");
        }

        ServiceResult<IReadOnlyCollection<GameContext>> gameInfoResult = await mediator.Send(new GetGameContextRequest(request.GameId, request.PlayerId), cancelToken);

        if (gameInfoResult.HasSucceeded == false || gameInfoResult.SuccessValue is not { Count: > 0 })
        {
            logger.LogWarning("The game info of Game Id {GameId} could not be read to start a Battle. Errors: {Errors}", request.GameId, string.Join("; ", gameInfoResult.Errors));

            return ServiceResult<InitiateBattleResult>.Fail(gameInfoResult.Errors.Prepend("The battle could not be started."));
        }

        IReadOnlyDictionary<int, MoveDirection> entryDirections = await battleEntryDirectionReader.GetEntryDirectionsAsync(
            context,
            request.GameId,
            campaignMapTileId,
            unitInstanceIds,
            gameInfoResult.SuccessValue.First(),
            cancelToken);

        ServiceResult<int> battleResult = await battleEngagementService.CommenceAsync(
            context,
            new BattleEngagement
            {
                GameId = request.GameId,
                Attackers = attackers,
                Defenders = defenders,
                CampaignMapTileId = campaignMapTileId,
                StepDirectionsByAttackerId = entryDirections,
                RoundNumber = turnResult.SuccessValue.RoundNumber,
                PlayerTurnId = turnResult.SuccessValue.PlayerTurnId
            },
            cancelToken);

        if (battleResult.HasSucceeded == false)
        {
            logger.LogWarning("Player Id {PlayerId} could not start a Battle on Campaign Map Tile Id {CampaignMapTileId}. Errors: {Errors}",
                request.PlayerId, campaignMapTileId, string.Join("; ", battleResult.Errors));

            return ServiceResult<InitiateBattleResult>.Fail(battleResult.Errors.Prepend("The battle could not be started."));
        }

        logger.LogInformation("Player Id {PlayerId} started Battle Id {BattleId} on Campaign Map Tile Id {CampaignMapTileId} with {AttackerCount} Unit(s) against {DefenderCount}.",
            request.PlayerId, battleResult.SuccessValue, campaignMapTileId, attackers.Count, defenders.Count);

        return ServiceResult<InitiateBattleResult>.Succeed(new InitiateBattleResult { BattleId = battleResult.SuccessValue, CampaignMapTileId = campaignMapTileId });
    }

    private ServiceResult<InitiateBattleResult>? ValidateOwnership(InitiateBattleRequest request, IReadOnlyCollection<int> unitInstanceIds, IReadOnlyCollection<UnitInstance> attackers)
    {
        if (attackers.Count != unitInstanceIds.Count)
        {
            logger.LogWarning("Not all of Unit Instance Ids {UnitInstanceIds} were found in Game Id {GameId}.", string.Join(", ", unitInstanceIds), request.GameId);

            return ServiceResult<InitiateBattleResult>.NotFound("One or more of the selected forces is not in this game.");
        }

        if (attackers.Any(attacker => attacker.PlayerId != request.PlayerId))
        {
            logger.LogWarning("Player Id {PlayerId} tried to attack with Unit Instance Ids {UnitInstanceIds}, which are not all theirs.", request.PlayerId, string.Join(", ", unitInstanceIds));

            return ServiceResult<InitiateBattleResult>.Forbidden("One or more of the selected forces does not belong to you.");
        }

        return null;
    }

    private static string? DescribeWhyTheyCannotAttack(IReadOnlyCollection<UnitInstance> attackers)
    {
        if (attackers.Select(attacker => attacker.CampaignMapTileId).Distinct().Count() > 1)
        {
            return "The selected forces must be on the same tile to attack together.";
        }

        if (attackers.Any(attacker => attacker.HealthyCount + attacker.InjuredCount <= 0))
        {
            return "A force with no troops left cannot attack.";
        }

        if (attackers.Any(attacker => attacker.BattleId is not null))
        {
            return "A force that is already in battle cannot start another.";
        }

        if (attackers.Any(attacker => attacker.BuildingStructureInstanceId is not null))
        {
            return "A force that is building cannot attack.";
        }

        return null;
    }
}
