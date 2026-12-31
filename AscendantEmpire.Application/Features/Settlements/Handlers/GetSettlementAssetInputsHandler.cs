using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.Settlements.GetSettlementAssetInputs;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Settlements.Handlers;

public record GetSettlementAssetInputsRequest(
    int GameId,
    int PlayerId,
    int SettlementId
) : IRequest<ServiceResult<SettlementAssetInputs>>;

/// <remarks>
/// Registered and run by <c>ValidationBehaviour</c> before the handler is reached, so the handler does not invoke it itself.
/// </remarks>
internal class GetSettlementAssetInputsRequestValidator : Validator<GetSettlementAssetInputsRequest>
{
    public GetSettlementAssetInputsRequestValidator()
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
/// What one of the Player's Settlements has harvested into store over the latest Rounds, Asset by Asset.
/// </summary>
/// <remarks>
/// <para>
/// A Settlement the Player does not hold, or one that has been razed, is reported as not found, so the endpoint cannot be used to learn where a rival's Settlements are.
/// A captured Settlement reports only what it has harvested for this Player.
/// </para>
/// <para>
/// No row means zero, but only from the Round the Game began recording and the Settlement was founded. Earlier Rounds are left out.
/// </para>
/// </remarks>
internal class GetSettlementAssetInputsHandler(
    ILogger<GetSettlementAssetInputsHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    ICampaignTurnService campaignTurnService
) : IRequestHandler<GetSettlementAssetInputsRequest, ServiceResult<SettlementAssetInputs>>
{
    /// <summary>
    /// The most Rounds reported, the current one included.
    /// </summary>
    internal const int MAX_ROUNDS = 20;

    public async Task<ServiceResult<SettlementAssetInputs>> Handle(GetSettlementAssetInputsRequest request, CancellationToken cancelToken)
    {
        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        int? foundedOnRound = await context.Settlements
            .Where(settlement => settlement.Id == request.SettlementId && settlement.GameId == request.GameId)
            .Where(settlement => settlement.StructureInstance.OwnedByPlayerId == request.PlayerId && settlement.StructureInstance.RemovedOnTurnId == null)
            .Select(settlement => (int?)settlement.FoundedOnRoundNumber)
            .SingleOrDefaultAsync(cancelToken);

        if (foundedOnRound is null)
        {
            logger.LogWarning("Settlement {SettlementId} is not one Player {PlayerId} holds in Game {GameId}", request.SettlementId, request.PlayerId, request.GameId);

            return ServiceResult<SettlementAssetInputs>.NotFound($"Settlement {request.SettlementId} was not found.");
        }

        ServiceResult<int> currentRoundResult = await campaignTurnService.GetCurrentRoundNumberAsync(context, request.GameId, cancelToken);

        if (currentRoundResult.HasSucceeded == false)
        {
            return new ServiceResult<SettlementAssetInputs>
            {
                StatusCode = currentRoundResult.StatusCode,
                Errors = currentRoundResult.Errors
            };
        }

        int currentRound = currentRoundResult.SuccessValue;

        int firstRecordedRound = await context.PlayerAssetProductions
            .Where(row => row.Player.GameId == request.GameId)
            .MinAsync(row => (int?)row.RoundNumber, cancelToken) ?? currentRound;

        int firstRound = Math.Max(Math.Max(firstRecordedRound, foundedOnRound.Value), currentRound - MAX_ROUNDS + 1);
        int[] roundNumbers = [.. Enumerable.Range(firstRound, currentRound - firstRound + 1)];

        var rows = await context.PlayerAssetProductions
            .Where(row => row.PlayerId == request.PlayerId && row.SettlementId == request.SettlementId && row.RoundNumber >= firstRound)
            .Where(row => row.ProducedQuantity > row.LostQuantity)
            .Select(row => new
            {
                row.RoundNumber,
                row.AssetId,
                row.Asset.DisplayName,
                row.Asset.IconPath,
                row.Asset.AssetGrade,
                RawStored = row.ProducedQuantity - row.LostQuantity
            })
            .ToListAsync(cancelToken);

        SettlementAssetInput[] assets =
        [
            .. rows
                .GroupBy(row => new { row.AssetId, row.DisplayName, row.IconPath, row.AssetGrade })
                .OrderByDescending(group => group.Sum(row => row.RawStored))
                .ThenBy(group => group.Key.DisplayName)
                .ThenBy(group => group.Key.AssetGrade)
                .Select(group =>
                {
                    Dictionary<int, long> rawStoredByRound = group.ToDictionary(row => row.RoundNumber, row => row.RawStored);

                    return new SettlementAssetInput
                    {
                        AssetId = group.Key.AssetId,
                        DisplayName = group.Key.DisplayName,
                        IconPath = group.Key.IconPath,
                        AssetGrade = group.Key.AssetGrade,
                        Quantities = [.. roundNumbers.Select(round => ScaledAmount.FromRaw(rawStoredByRound.GetValueOrDefault(round)).ToWholeRoundedDown())]
                    };
                })
        ];

        return ServiceResult<SettlementAssetInputs>.Succeed(new SettlementAssetInputs
        {
            SettlementId = request.SettlementId,
            RoundNumbers = roundNumbers,
            Assets = assets
        });
    }
}
