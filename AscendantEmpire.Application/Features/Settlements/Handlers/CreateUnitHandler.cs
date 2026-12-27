using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Features.Settlements.Classes;
using AscendantEmpire.Application.Features.Settlements.Services;

using Microsoft.Extensions.Logging;

namespace AscendantEmpire.Application.Features.Settlements.Handlers;

public record CreateUnitRequest(int GameId, int PlayerId, int SettlementId, int UnitTemplateId, int Troops) : IRequest<ServiceResultBase>;

internal class CreateUnitRequestValidator : Validator<CreateUnitRequest>
{
    public CreateUnitRequestValidator()
    {
        RuleFor(x => x.GameId)
            .GreaterThan(0).WithMessage("Game Id is required.");

        RuleFor(x => x.PlayerId)
            .GreaterThan(0).WithMessage("Player Id is required.");

        RuleFor(x => x.SettlementId)
            .GreaterThan(0).WithMessage("Settlement Id is required.");

        RuleFor(x => x.UnitTemplateId)
            .GreaterThan(0).WithMessage("Unit Template Id is required.");

        RuleFor(x => x.Troops)
            .GreaterThan(0).WithMessage("The number of troops must be greater than zero.");
    }
}

/// <summary>
/// Recruits a Unit in one of the Player's finished Settlements. The rules are <see cref="ISettlementRecruitmentService"/>'s.
/// </summary>
internal class CreateUnitHandler(
    ILogger<CreateUnitHandler> logger,
    ISettlementRecruitmentService settlementRecruitmentService
) : IRequestHandler<CreateUnitRequest, ServiceResultBase>
{
    public async Task<ServiceResultBase> Handle(CreateUnitRequest request, CancellationToken cancelToken)
    {
        var validator = new CreateUnitRequestValidator();
        ValidationResult validationResult = validator.Validate(request);

        if (validationResult.IsValid == false)
        {
            IEnumerable<string> errors = validationResult.Errors.Select(e => e.ErrorMessage);
            logger.LogWarning("Validation failed for {Request}: {Errors}", nameof(CreateUnitRequest), string.Join("; ", errors));

            return ServiceResultBase.Fail(errors.Prepend($"Validation failed for {nameof(CreateUnitRequest)}."));
        }

        return await settlementRecruitmentService.RecruitUnitAsync(
            request.GameId,
            request.PlayerId,
            request.SettlementId,
            new UnitToRecruit(request.UnitTemplateId, request.Troops),
            cancelToken);
    }
}
