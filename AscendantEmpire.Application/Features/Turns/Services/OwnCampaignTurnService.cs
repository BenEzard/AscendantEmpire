using AscendantEmpire.Application.Features.Diplomacy.Classes;
using AscendantEmpire.BackendContracts.Turns.GetCurrentCampaignTurn;

using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Turns.Services;

/// <inheritdoc cref="IOwnCampaignTurnService"/>
internal sealed class OwnCampaignTurnService(
    ILogger<OwnCampaignTurnService> logger,
    ICampaignTurnService campaignTurnService) : IOwnCampaignTurnService
{
    /// <inheritdoc />
    public async Task<ServiceResult<OwnCampaignTurn>> GetOwnCampaignTurnAsync(int gameId, int playerId, string action, CancellationToken cancelToken)
    {
        ServiceResult<CurrentCampaignTurn> turnResult = await campaignTurnService.GetCurrentCampaignTurnAsync(gameId, cancelToken);

        if (turnResult.HasSucceeded == false || turnResult.SuccessValue is null)
        {
            logger.LogWarning("No current campaign turn for Game Id {GameId}, so Player Id {PlayerId} was refused when trying to {Action}. Errors: {Errors}",
                gameId, playerId, action, string.Join("; ", turnResult.Errors));

            return ServiceResult<OwnCampaignTurn>.Fail($"No turn is in progress in this game, so you cannot {action}.");
        }

        CurrentCampaignTurn currentTurn = turnResult.SuccessValue;

        if (currentTurn.PlayerId != playerId)
        {
            logger.LogInformation("Player Id {PlayerId} tried to {Action} during Player Id {CurrentPlayerId}'s turn in Game Id {GameId}.",
                playerId, action, currentTurn.PlayerId, gameId);

            // Read again as the Player sees it, so the refusal does not name somebody they have not met.
            ServiceResult<CurrentCampaignTurn> turnAsSeen = await campaignTurnService.GetCurrentCampaignTurnForViewerAsync(gameId, playerId, cancelToken);
            string turnOwner = turnAsSeen is { SuccessValue.FactionName: string factionName } && factionName != UnknownPeople.DISPLAY_NAME ? factionName : "another people";

            return ServiceResult<OwnCampaignTurn>.Forbidden($"It is {turnOwner}'s turn, so you cannot {action} yet.");
        }

        if (currentTurn.PlayerTurnId is not int playerTurnId)
        {
            logger.LogError("Game Id {GameId} has a current campaign turn for Player Id {PlayerId} but no open Player Turn, so they could not {Action}.",
                gameId, playerId, action);

            return ServiceResult<OwnCampaignTurn>.Fail($"Your turn has not been opened properly, so you cannot {action}.");
        }

        return ServiceResult<OwnCampaignTurn>.Succeed(new OwnCampaignTurn(playerTurnId, currentTurn.CurrentRoundNumber));
    }
}
