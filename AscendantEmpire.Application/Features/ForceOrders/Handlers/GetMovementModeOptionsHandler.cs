using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Units.Classes;
using AscendantEmpire.BackendContracts.ForceOrders.SetMovementMode;
using AscendantEmpire.Domain.Entities.Units;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.ForceOrders.Handlers;

/// <summary>
/// A request for what the Movement Mode picker has to say about the player's own selected Forces.
/// </summary>
public record GetMovementModeOptionsRequest(int GameId, int PlayerId, IReadOnlyCollection<int> UnitInstanceIds) : IRequest<ServiceResult<MovementModeOptions>>;

internal class GetMovementModeOptionsHandler(
    ILogger<GetMovementModeOptionsHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory
) : IRequestHandler<GetMovementModeOptionsRequest, ServiceResult<MovementModeOptions>>
{
    public async Task<ServiceResult<MovementModeOptions>> Handle(GetMovementModeOptionsRequest request, CancellationToken cancelToken)
    {
        int[] unitInstanceIds = [.. request.UnitInstanceIds.Distinct()];

        if (unitInstanceIds.Length == 0)
        {
            return ServiceResult<MovementModeOptions>.Fail("Select at least one force to change its movement mode.");
        }

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        List<int> commandIds = await context.UnitInstances
            .Where(unit => unit.GameId == request.GameId && unit.PlayerId == request.PlayerId && unitInstanceIds.Contains(unit.Id))
            .Select(unit => unit.CommandId)
            .ToListAsync(cancelToken);

        // A rival's Force reads as not found, so the endpoint gives nothing away about it.
        if (commandIds.Count != unitInstanceIds.Length)
        {
            logger.LogWarning("Not all of Unit Instance Ids {UnitInstanceIds} are ones Player Id {PlayerId} holds in Game Id {GameId}.",
                string.Join(", ", unitInstanceIds), request.PlayerId, request.GameId);

            return ServiceResult<MovementModeOptions>.NotFound("One or more of the selected forces was not found.");
        }

        List<Command> commands = await context.Commands
            .AsNoTracking()
            .Include(command => command.Units)
            .Where(command => commandIds.Contains(command.Id))
            .ToListAsync(cancelToken);

        // Only Units with troops, as when the order is given.
        IEnumerable<int> templateIds = commands
            .SelectMany(command => command.Units)
            .Where(unit => unit.HealthyCount + unit.InjuredCount > 0)
            .Select(unit => unit.UnitTemplateId);

        return ServiceResult<MovementModeOptions>.Succeed(new MovementModeOptions
        {
            StealthRefusal = await StealthRefusalQuery.GetRefusalAsync(context, templateIds, cancelToken),
            IsStealthDelayed = commands.Exists(command => MovementModeRules.HasActedOutsideStealth(command, command.Units))
        });
    }
}
