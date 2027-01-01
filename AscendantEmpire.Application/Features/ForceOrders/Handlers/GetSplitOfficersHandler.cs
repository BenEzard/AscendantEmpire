using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Military;
using AscendantEmpire.BackendContracts.ForceOrders.SplitForce;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.ForceOrders.Handlers;

/// <summary>
/// A request for the officers of one of the player's own Commands.
/// </summary>
public record GetSplitOfficersRequest(int GameId, int PlayerId, int CommandId) : IRequest<ServiceResult<SplitOfficers>>;

internal class GetSplitOfficersHandler(
    ILogger<GetSplitOfficersHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory
) : IRequestHandler<GetSplitOfficersRequest, ServiceResult<SplitOfficers>>
{
    public async Task<ServiceResult<SplitOfficers>> Handle(GetSplitOfficersRequest request, CancellationToken cancelToken)
    {
        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        // A rival's Command reads as not found, so the endpoint cannot be used to find out which ids exist.
        bool isOwnCommand = await context.Commands
            .AnyAsync(command => command.Id == request.CommandId && command.GameId == request.GameId && command.OwnerPlayerId == request.PlayerId, cancelToken);

        if (isOwnCommand == false)
        {
            logger.LogWarning("Command Id {CommandId} is not one Player Id {PlayerId} holds in Game Id {GameId}.", request.CommandId, request.PlayerId, request.GameId);

            return ServiceResult<SplitOfficers>.NotFound($"Command {request.CommandId} was not found.");
        }

        return ServiceResult<SplitOfficers>.Succeed(new SplitOfficers
        {
            Officers = await CommandOfficerReader.ReadAsync(context, request.PlayerId, [request.CommandId], cancelToken)
        });
    }
}
