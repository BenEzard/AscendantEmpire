using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.Units;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.ForceOrders.Handlers;

/// <summary>
/// A request to divide a Command into groups for the Battle it is in.
/// </summary>
/// <param name="Groups">The Unit ids of each group. Together they are every Unit of the Command still waiting to be deployed.</param>
public record SetBattleGroupsRequest(int GameId, int PlayerId, IReadOnlyCollection<IReadOnlyCollection<int>> Groups) : IRequest<ServiceResultBase>;

internal class SetBattleGroupsRequestValidator : Validator<SetBattleGroupsRequest>
{
    public SetBattleGroupsRequestValidator()
    {
        RuleFor(x => x.GameId)
            .GreaterThan(0).WithMessage("Game Id is required.");

        RuleFor(x => x.PlayerId)
            .GreaterThan(0).WithMessage("Player Id is required.");

        RuleFor(x => x.Groups)
            .NotEmpty().WithMessage("The groups are required.")
            .Must(groups => groups is null || groups.All(group => group is { Count: > 0 })).WithMessage("Every group must have at least one unit.")
            .Must(groups => groups is null || HasNoRepeats(groups)).WithMessage("A unit can only be in one group.");
    }

    private static bool HasNoRepeats(IReadOnlyCollection<IReadOnlyCollection<int>> groups)
    {
        int[] unitIds = [.. groups.SelectMany(group => group ?? [])];

        return unitIds.Distinct().Count() == unitIds.Length;
    }
}

/// <summary>
/// Divides the undeployed Units of a Command into groups that are deployed separately, or puts them back together.
/// </summary>
/// <remarks>
/// It is free, needs no Turn, and can be repeated until a group is deployed. The Command itself never changes, so no order is recorded.
/// See "Dividing a Command" in <c>docs/design/battlefield-maps.md</c>.
/// </remarks>
internal class SetBattleGroupsHandler(ILogger<SetBattleGroupsHandler> logger, IDbContextFactory<AscendantEmpireContext> dbFactory)
    : IRequestHandler<SetBattleGroupsRequest, ServiceResultBase>
{
    public async Task<ServiceResultBase> Handle(SetBattleGroupsRequest request, CancellationToken cancelToken)
    {
        ValidationResult validationResult = new SetBattleGroupsRequestValidator().Validate(request);

        if (!validationResult.IsValid)
        {
            string[] errors = [.. validationResult.Errors.Select(e => e.ErrorMessage)];
            logger.LogWarning("Validation failed for {RequestName}. Errors: {Errors}", nameof(SetBattleGroupsRequest), string.Join("; ", errors));

            return Fail(errors);
        }

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        int[] unitIds = [.. request.Groups.SelectMany(group => group)];

        Dictionary<int, UnitInstance> unitsById = await context.UnitInstances
            .Where(unit => unit.GameId == request.GameId && unitIds.Contains(unit.Id))
            .ToDictionaryAsync(unit => unit.Id, cancelToken);

        if (unitsById.Count != unitIds.Length)
        {
            string missingIds = string.Join(", ", unitIds.Except(unitsById.Keys));
            logger.LogWarning("Unit Instance Ids {UnitInstanceIds} were not found in Game Id {GameId}.", missingIds, request.GameId);

            return NotFound($"Unit Instance Ids {missingIds} are not in this game.");
        }

        if (unitsById.Values.FirstOrDefault(unit => unit.PlayerId != request.PlayerId) is UnitInstance otherPlayersUnit)
        {
            logger.LogWarning("Player Id {PlayerId} tried to group Unit Instance Id {UnitInstanceId}, which belongs to Player Id {OwnerPlayerId}.",
                request.PlayerId, otherPlayersUnit.Id, otherPlayersUnit.PlayerId);

            return new ServiceResultBase { StatusCode = ServiceResultStatus.Forbidden, Errors = [$"Unit Instance Id {otherPlayersUnit.Id} does not belong to you."] };
        }

        UnitInstance firstUnit = unitsById[unitIds[0]];

        if (firstUnit.CommandId is not int commandId || unitsById.Values.Any(unit => unit.CommandId != commandId))
        {
            return Refuse(unitIds, "Only the units of one command can be divided into groups.");
        }

        if (firstUnit.BattleId is not int battleId)
        {
            return Refuse(unitIds, "This command is not in a battle.");
        }

        var commandUnits = await context.UnitInstances
            .Where(unit => unit.CommandId == commandId && unit.BattleId == battleId)
            .Select(unit => new { unit.Id, unit.BattleGroupNumber, IsDeployed = unit.BattleMapTileId != null, IsAlive = unit.HealthyCount + unit.InjuredCount > 0 })
            .ToListAsync(cancelToken);

        if (commandUnits.Where(unit => unit.IsAlive && !unit.IsDeployed).Select(unit => unit.Id).ToHashSet().SetEquals(unitIds) == false)
        {
            return Refuse(unitIds, "The groups must cover every unit of the command that is still waiting to be deployed.");
        }

        // A group already on the map keeps its number, so nobody still waiting can be put into it.
        HashSet<int?> takenNumbers = [.. commandUnits.Where(unit => unit.IsDeployed).Select(unit => unit.BattleGroupNumber)];
        IEnumerable<int?> freeNumbers = Enumerable.Range(1, takenNumbers.Count + request.Groups.Count)
            .Select(number => (int?)number)
            .Prepend(null)
            .Where(number => !takenNumbers.Contains(number));

        foreach ((IReadOnlyCollection<int> group, int? number) in request.Groups.Zip(freeNumbers))
        {
            foreach (int unitId in group)
            {
                unitsById[unitId].BattleGroupNumber = number;
            }
        }

        await context.SaveChangesAsync(cancelToken);

        logger.LogInformation("Player Id {PlayerId} divided Command Id {CommandId} into {GroupCount} group(s) for Battle Id {BattleId}.", request.PlayerId, commandId, request.Groups.Count, battleId);

        return SuccessNoContent();
    }

    private ServiceResultBase Refuse(int[] unitIds, string error)
    {
        logger.LogWarning("Grouping Unit Instance Ids {UnitInstanceIds} was refused: {Reason}", string.Join(", ", unitIds), error);

        return Fail(error);
    }
}
