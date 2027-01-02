using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Features.Units.Classes;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Forces;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.ForceOrders.Handlers;

/// <summary>
/// A request to change how the given Forces travel on the campaign map.
/// </summary>
public record SetMovementModeRequest(
    int GameId,
    int PlayerId,
    IReadOnlyCollection<int> UnitInstanceIds,
    MovementMode MovementMode
) : IRequest<ServiceResultBase>;

internal class SetMovementModeRequestValidator : Validator<SetMovementModeRequest>
{
    public SetMovementModeRequestValidator()
    {
        RuleFor(x => x.GameId)
            .GreaterThan(0).WithMessage("Game Id is required.");

        RuleFor(x => x.PlayerId)
            .GreaterThan(0).WithMessage("Player Id is required.");

        RuleFor(x => x.MovementMode)
            .IsInEnum().WithMessage("Movement Mode is not one that exists.");
    }
}

/// <summary>
/// Changes the Movement Mode of every selected Force, or of none of them.
/// </summary>
internal class SetMovementModeHandler(
    ILogger<SetMovementModeHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    IOwnCampaignTurnService ownCampaignTurnService
) : IRequestHandler<SetMovementModeRequest, ServiceResultBase>
{
    public async Task<ServiceResultBase> Handle(SetMovementModeRequest request, CancellationToken cancelToken)
    {
        var validator = new SetMovementModeRequestValidator();
        ValidationResult validationResult = validator.Validate(request);

        if (!validationResult.IsValid)
        {
            IEnumerable<string> errors = validationResult.Errors.Select(e => e.ErrorMessage);
            logger.LogWarning("Validation failed for {Request}. Errors: {Errors}", nameof(SetMovementModeRequest), string.Join("; ", errors));

            return Fail(errors.Prepend($"Validation failed for {nameof(SetMovementModeRequest)}."));
        }

        int[] unitInstanceIds = [.. (request.UnitInstanceIds ?? []).Distinct()];

        if (unitInstanceIds.Length == 0)
        {
            return Fail(["Select at least one force to change its movement mode."]);
        }

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        var selectedUnits = await context.UnitInstances
            .Where(unit => unit.GameId == request.GameId && unitInstanceIds.Contains(unit.Id))
            .Select(unit => new { unit.PlayerId, unit.CommandId })
            .ToListAsync(cancelToken);

        if (selectedUnits.Count != unitInstanceIds.Length)
        {
            logger.LogWarning("Not all of Unit Instance Ids {UnitInstanceIds} were found in Game Id {GameId}.", string.Join(", ", unitInstanceIds), request.GameId);

            return NotFound("One or more of the selected forces is not in this game.");
        }

        if (selectedUnits.Any(unit => unit.PlayerId != request.PlayerId))
        {
            logger.LogWarning("Player Id {PlayerId} tried to change the movement mode of Unit Instance Ids {UnitInstanceIds}, which are not all theirs.",
                request.PlayerId, string.Join(", ", unitInstanceIds));

            return new ServiceResultBase { StatusCode = ServiceResultStatus.Forbidden, Errors = ["One or more of the selected forces does not belong to you."] };
        }

        ServiceResult<OwnCampaignTurn> turnResult = await ownCampaignTurnService.GetOwnCampaignTurnAsync(request.GameId, request.PlayerId, "change a movement mode", cancelToken);

        if (turnResult.HasSucceeded == false)
        {
            return new ServiceResultBase { StatusCode = turnResult.StatusCode, Errors = turnResult.Errors };
        }

        int[] commandIds = [.. selectedUnits.Select(unit => unit.CommandId).Distinct()];

        List<Command> commands = await context.Commands
            .Include(command => command.Units)
            .Where(command => commandIds.Contains(command.Id))
            .ToListAsync(cancelToken);

        string? refusal = await GetRefusalAsync(context, [.. commands.SelectMany(command => command.Units)], request.MovementMode, cancelToken);

        if (refusal is not null)
        {
            logger.LogInformation("Refused Movement Mode {MovementMode} for Command Ids {CommandIds}: {Refusal}", request.MovementMode, string.Join(", ", commandIds), refusal);

            return Fail([refusal]);
        }

        foreach (Command command in commands)
        {
            MovementModeRules.LeaveMode(command, command.Units);
            command.MovementMode = request.MovementMode;
        }

        await context.SaveChangesAsync(cancelToken);

        logger.LogInformation("Player Id {PlayerId} set Command Ids {CommandIds} to Movement Mode {MovementMode}.", request.PlayerId, string.Join(", ", commandIds), request.MovementMode);

        return SuccessNoContent();
    }

    /// <returns>Why the Forces these Units make up cannot take the mode, or null when they can.</returns>
    private static async Task<string?> GetRefusalAsync(AscendantEmpireContext context, IReadOnlyCollection<UnitInstance> units, MovementMode movementMode, CancellationToken cancelToken)
    {
        if (units.Any(unit => unit.BattleId is not null))
        {
            return "A force that is in battle cannot change its movement mode.";
        }

        if (units.Any(unit => unit.BuildingStructureInstanceId is not null))
        {
            return "A force that is building is always Unafraid.";
        }

        if (movementMode != MovementMode.Stealth)
        {
            return null;
        }

        // Only Units with troops, as in the spotting roll.
        int[] templateIds = [.. units.Where(unit => unit.HealthyCount + unit.InjuredCount > 0).Select(unit => unit.UnitTemplateId).Distinct()];

        string? conspicuousUnitName = await context.CompiledUnitTemplates
            .Where(compiled => templateIds.Contains(compiled.UnitTemplateId))
            .Where(compiled => compiled.Capabilities.Any(capability => capability.TagCode == CapabilityTagCodes.CONSPICUOUS))
            .Select(compiled => compiled.DisplayName)
            .FirstOrDefaultAsync(cancelToken);

        return conspicuousUnitName is null ? null : $"{conspicuousUnitName} is too conspicuous to hide, so its force cannot use Stealth.";
    }
}
