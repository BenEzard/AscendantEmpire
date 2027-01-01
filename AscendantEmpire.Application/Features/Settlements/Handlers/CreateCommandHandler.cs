using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Features.Settlements.Services;
using AscendantEmpire.BackendContracts.Settlements.CreateCommand;

using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Settlements.Handlers;

public record CreateCommandRequest(int GameId, int PlayerId, int SettlementId, IReadOnlyCollection<UnitToRecruit> Units) : IRequest<ServiceResult<CreateCommandResult>>;

internal class CreateCommandRequestValidator : Validator<CreateCommandRequest>
{
    /// <summary>Bounds the size of one request. It is not a game rule: the limit on troops is <see cref="Military.CommandTroopLimits"/>'s.</summary>
    internal const int MAX_UNITS = 100;

    public CreateCommandRequestValidator()
    {
        RuleFor(x => x.GameId)
            .GreaterThan(0).WithMessage("Game Id is required.");

        RuleFor(x => x.PlayerId)
            .GreaterThan(0).WithMessage("Player Id is required.");

        RuleFor(x => x.SettlementId)
            .GreaterThan(0).WithMessage("Settlement Id is required.");

        RuleFor(x => x.Units)
            .NotEmpty().WithMessage("A command needs at least one unit.")
            .Must(units => units is null || units.Count <= MAX_UNITS).WithMessage($"A command can be recruited with at most {MAX_UNITS} units.");

        RuleForEach(x => x.Units)
            .Must(unit => unit.UnitTemplateId > 0).WithMessage("Unit Template Id is required.")
            .Must(unit => unit.Troops > 0).WithMessage("The number of troops must be greater than zero.");
    }
}

/// <summary>
/// Recruits a Command and all of its Units in one of the Player's finished Settlements. The rules are <see cref="ISettlementRecruitmentService"/>'s.
/// </summary>
internal class CreateCommandHandler(
    ILogger<CreateCommandHandler> logger,
    ISettlementRecruitmentService settlementRecruitmentService
) : IRequestHandler<CreateCommandRequest, ServiceResult<CreateCommandResult>>
{
    public async Task<ServiceResult<CreateCommandResult>> Handle(CreateCommandRequest request, CancellationToken cancelToken)
    {
        var validator = new CreateCommandRequestValidator();
        ValidationResult validationResult = validator.Validate(request);

        if (validationResult.IsValid == false)
        {
            IEnumerable<string> errors = validationResult.Errors.Select(e => e.ErrorMessage);
            logger.LogWarning("Validation failed for {Request}: {Errors}", nameof(CreateCommandRequest), string.Join("; ", errors));

            return ServiceResult<CreateCommandResult>.Fail(errors.Prepend($"Validation failed for {nameof(CreateCommandRequest)}."));
        }

        return await settlementRecruitmentService.RecruitCommandAsync(request.GameId, request.PlayerId, request.SettlementId, request.Units, cancelToken);
    }
}
