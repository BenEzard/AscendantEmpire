using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.BackendContracts.Settlements.GetSettlementPopulation;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Settlements.Handlers;

public record GetSettlementPopulationRequest(
    int GameId,
    int PlayerId,
    int SettlementId
) : IRequest<ServiceResult<SettlementPopulation>>;

internal class GetSettlementPopulationRequestValidator : Validator<GetSettlementPopulationRequest>
{
    public GetSettlementPopulationRequestValidator()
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
/// The latest Rounds' births and arrivals in one of the Player's Settlements, for the Settlement Manager's Population page.
/// </summary>
/// <remarks>
/// A Settlement the Player does not hold, or one that has been razed, is reported as not found, so the endpoint cannot be used to learn where a rival's Settlements are.
/// </remarks>
internal class GetSettlementPopulationHandler(
    ILogger<GetSettlementPopulationHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory
) : IRequestHandler<GetSettlementPopulationRequest, ServiceResult<SettlementPopulation>>
{
    /// <summary>
    /// The most Rounds listed.
    /// </summary>
    internal const int MAX_ROUNDS = 10;

    public async Task<ServiceResult<SettlementPopulation>> Handle(GetSettlementPopulationRequest request, CancellationToken cancelToken)
    {
        var validator = new GetSettlementPopulationRequestValidator();
        ValidationResult validationResult = validator.Validate(request);

        if (validationResult.IsValid == false)
        {
            IEnumerable<string> errors = validationResult.Errors.Select(e => e.ErrorMessage);
            string error = $"Validation failed for {nameof(GetSettlementPopulationRequest)}.";
            logger.LogWarning("Validation failed for {RequestName}. Errors: {Errors}", nameof(GetSettlementPopulationRequest), string.Join("; ", errors));

            return ServiceResult<SettlementPopulation>.Fail(errors.Prepend(error));
        }

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        bool isHeld = await context.Settlements
            .Where(settlement => settlement.Id == request.SettlementId && settlement.GameId == request.GameId)
            .AnyAsync(settlement => settlement.StructureInstance.OwnedByPlayerId == request.PlayerId && settlement.StructureInstance.RemovedOnTurnId == null, cancelToken);

        if (isHeld == false)
        {
            logger.LogWarning("Settlement {SettlementId} is not one Player {PlayerId} holds in Game {GameId}", request.SettlementId, request.PlayerId, request.GameId);

            return ServiceResult<SettlementPopulation>.NotFound($"Settlement {request.SettlementId} was not found.");
        }

        List<SettlementPopulationRound> rounds = await context.SettlementPopulationChanges
            .Where(change => change.SettlementId == request.SettlementId)
            .OrderByDescending(change => change.RoundNumber)
            .Take(MAX_ROUNDS)
            .Select(change => new SettlementPopulationRound { RoundNumber = change.RoundNumber, Births = change.Births, Arrivals = change.Arrivals })
            .ToListAsync(cancelToken);

        return ServiceResult<SettlementPopulation>.Succeed(new SettlementPopulation { SettlementId = request.SettlementId, Rounds = rounds });
    }
}
