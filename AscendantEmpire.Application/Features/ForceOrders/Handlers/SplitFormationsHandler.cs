using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Services;
using AscendantEmpire.Application.Features.ForceOrders.ContextActions;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Military;
using AscendantEmpire.Application.Features.Military.Handlers;
using AscendantEmpire.Application.Features.Turns.Services;
using AscendantEmpire.Application.Features.Units.Classes;
using AscendantEmpire.Application.Features.Units.Services;
using AscendantEmpire.BackendContracts.ForceOrders.SplitForce;
using AscendantEmpire.BackendContracts.Military.GetOrganisationStructure;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Forces;
using AscendantEmpire.Domain.Enums.UnitDesigns;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.ForceOrders.Handlers;

/// <summary>
/// A request to divide a Command, or a commissioned Unit, into several Forces where it stands.
/// </summary>
/// <param name="UnitInstanceIds">Every Unit of the Force.</param>
/// <param name="Groups">The Forces to produce. The first with two or more Units keeps the original Command.</param>
public record SplitFormationsRequest(
    int GameId,
    int PlayerId,
    IReadOnlyCollection<int> UnitInstanceIds,
    IReadOnlyCollection<SplitFormationsGroup> Groups
) : IRequest<ServiceResultBase>;

internal class SplitFormationsRequestValidator : Validator<SplitFormationsRequest>
{
    public SplitFormationsRequestValidator()
    {
        RuleFor(x => x.GameId)
            .GreaterThan(0).WithMessage("Game Id is required.");

        RuleFor(x => x.PlayerId)
            .GreaterThan(0).WithMessage("Player Id is required.");

        RuleFor(x => x.UnitInstanceIds)
            .NotEmpty().WithMessage("The units of the force are required.");

        RuleFor(x => x.Groups)
            .Must(groups => groups is { Count: >= UnledSplitRules.MINIMUM_DIVISIONS }).WithMessage($"A split must produce at least {UnledSplitRules.MINIMUM_DIVISIONS} forces.");

        RuleForEach(x => x.Groups)
            .Must(group => group is { Pieces.Count: > 0 }).WithMessage("Every force must have at least one unit.")
            .Must(group => group is not { Pieces: not null } || group.Pieces.All(piece => piece is { Size: > 0 })).WithMessage("Every piece must be larger than zero.");
    }
}

/// <summary>
/// Divides a Force between and inside its Units, immediately and at the cost of its whole Turn.
/// </summary>
/// <remarks>
/// <para>
/// Each Unit survives as the piece that keeps the original, and every other piece becomes a new Unit. The original <see cref="Command"/> row is never deleted,
/// even with no Units left, because past orders refer to it.
/// </para>
/// <para>The rules are in <c>docs/design/units/military-organisation.md</c>, "Splitting and merging". <see cref="SplitForceHandler"/> splits an unled Unit that stands alone.</para>
/// </remarks>
internal class SplitFormationsHandler(
    ILogger<SplitFormationsHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    IOwnCampaignTurnService ownCampaignTurnService,
    IForceContextActionService contextActionService,
    IForceLifecycleWriter forceLifecycleWriter,
    ICargoDivisionService cargoDivisionService,
    ISpottingService spottingService,
    IMediator mediator
) : IRequestHandler<SplitFormationsRequest, ServiceResultBase>
{
    /// <summary>A Unit that is cut, with the new Units made from it.</summary>
    private sealed record CutUnit(UnitInstance Original, List<UnitInstance> NewUnits);

    /// <summary>The Units of each resulting Force, in the order asked for, and which of them were cut.</summary>
    private sealed record DividedForce(List<UnitInstance>[] Groups, List<CutUnit> CutUnits);

    public async Task<ServiceResultBase> Handle(SplitFormationsRequest request, CancellationToken cancelToken)
    {
        var validator = new SplitFormationsRequestValidator();
        ValidationResult validationResult = validator.Validate(request);

        if (!validationResult.IsValid)
        {
            IEnumerable<string> errors = validationResult.Errors.Select(e => e.ErrorMessage);
            string error = $"Validation failed for {nameof(SplitFormationsRequest)}.";
            logger.LogWarning("{Error} Errors: {Errors}", error, string.Join("; ", errors));

            return Fail(errors.Prepend(error));
        }

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        int[] unitIds = [.. request.UnitInstanceIds.Distinct()];

        List<UnitInstance> units = await context.UnitInstances
            .Include(unit => unit.Command)
            .Include(unit => unit.UnitTemplate)
                .ThenInclude(template => template.Compiled!)
                .ThenInclude(compiled => compiled.OrganisationTag)
            .Where(unit => unit.GameId == request.GameId && unitIds.Contains(unit.Id))
            .OrderBy(unit => unit.Id)
            .ToListAsync(cancelToken);

        if (units.Count != unitIds.Length)
        {
            string missingIds = string.Join(", ", unitIds.Except(units.Select(unit => unit.Id)));
            logger.LogWarning("Unit Instance Ids {UnitInstanceIds} were not found in Game Id {GameId}.", missingIds, request.GameId);

            return NotFound($"Unit Instance Ids {missingIds} are not in this game.");
        }

        if (units.Find(unit => unit.PlayerId != request.PlayerId) is UnitInstance otherPlayersUnit)
        {
            logger.LogWarning("Player Id {PlayerId} tried to split Unit Instance Id {UnitInstanceId}, which belongs to Player Id {OwnerPlayerId}.",
                request.PlayerId, otherPlayersUnit.Id, otherPlayersUnit.PlayerId);

            return new ServiceResultBase { StatusCode = ServiceResultStatus.Forbidden, Errors = [$"Unit Instance Id {otherPlayersUnit.Id} does not belong to you."] };
        }

        ServiceResult<OwnCampaignTurn> turnResult = await ownCampaignTurnService.GetOwnCampaignTurnAsync(request.GameId, request.PlayerId, "split a force", cancelToken);

        if (turnResult.HasSucceeded == false || turnResult.SuccessValue is null)
        {
            return new ServiceResultBase { StatusCode = turnResult.StatusCode, Errors = turnResult.Errors };
        }

        (int playerTurnId, int roundNumber) = turnResult.SuccessValue;

        IReadOnlyCollection<string> refusals = await GetStrategyRefusalsAsync(request, unitIds, cancelToken);

        if (refusals.Count == 0 && await CoversWholeForceAsync(context, request, units, cancelToken) == false)
        {
            refusals = ["The split must cover the whole force."];
        }

        if (refusals.Count > 0)
        {
            return Refuse(unitIds, refusals);
        }

        HashSet<int> unledUnitIds = [.. units.Where(unit => GetOrganisationTag(unit) is { LeadershipModel: LeadershipModel.Unled }).Select(unit => unit.Id)];

        List<List<UnitPiece>> groups = UnitDivisionRules.JoinPieces(
            [.. request.Groups.Select(group => group.Pieces.Select(piece => new UnitPiece(piece.UnitInstanceId, piece.Size, piece.KeepsOriginal)).ToList())],
            unledUnitIds);

        refusals = await GetDivisionRefusalsAsync(request.PlayerId, units, groups, cancelToken);

        if (refusals.Count > 0)
        {
            return Refuse(unitIds, refusals);
        }

        // Read before the split changes which Command anybody is in.
        Command? originalCommand = units[0].Command;
        ForceKey originalForce = ForceKey.Of(units[0].Id, units[0].CommandId);

        await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(cancelToken);

        if (await UnitDivision.TryClaimAsync(context, units, cancelToken) == false)
        {
            await transaction.RollbackAsync(cancelToken);

            return Refuse(unitIds, [UnitDivision.FORCE_CHANGED_ERROR]);
        }

        DividedForce divided = Divide(units, groups);
        AssignCommands(divided.Groups, originalCommand);

        ServiceResultBase recordResult = await forceLifecycleWriter.CreateAsync(context, [.. divided.CutUnits.SelectMany(cut => cut.NewUnits)], playerTurnId, cancelToken);

        if (recordResult.HasSucceeded)
        {
            // CreateAsync saves nothing when no Unit was cut, and a new Command needs its id below.
            await context.SaveChangesAsync(cancelToken);

            recordResult = await DivideCargoAsync(context, divided.CutUnits, cancelToken);
        }

        if (recordResult.HasSucceeded == false)
        {
            await transaction.RollbackAsync(cancelToken);

            logger.LogError("Recording a split of Unit Instance Ids {UnitInstanceIds} failed: {Errors}", string.Join(", ", unitIds), string.Join("; ", recordResult.Errors));

            return Fail(recordResult.Errors.Prepend("The split could not be recorded, so the force has been left as it was."));
        }

        await spottingService.CopySpottingAsync(
            context,
            request.GameId,
            originalForce,
            [.. divided.Groups.Select(group => ForceKey.Of(group[0].Id, group[0].CommandId))],
            cancelToken);

        context.ForceOrders.Add(BuildOrder(units[0], originalForce, divided.Groups, roundNumber));

        await context.SaveChangesAsync(cancelToken);
        await transaction.CommitAsync(cancelToken);

        logger.LogInformation("Player Id {PlayerId} split Unit Instance Ids {UnitInstanceIds} into {GroupCount} forces.",
            request.PlayerId, string.Join(", ", unitIds), divided.Groups.Length);

        return SuccessNoContent();
    }

    /// <summary>The toolbar's own rules, run again on fresh state, or nothing when they allow the split.</summary>
    private async Task<IReadOnlyCollection<string>> GetStrategyRefusalsAsync(SplitFormationsRequest request, int[] unitIds, CancellationToken cancelToken)
    {
        ServiceResult<ForceActionAvailability> result = await contextActionService.EvaluateActionAsync(request.GameId, request.PlayerId, unitIds, ForceActionType.SplitForce, cancelToken);

        if (result.HasSucceeded == false || result.SuccessValue is null)
        {
            return [.. result.Errors.Prepend("The split order could not be judged against the force's current situation.")];
        }

        return result.SuccessValue.IsEnabled ? [] : result.SuccessValue.DisabledReasons;
    }

    /// <summary>
    /// Whether the listed Units are all the living Units of one Force, and the pieces name exactly those Units.
    /// </summary>
    private static async Task<bool> CoversWholeForceAsync(
        AscendantEmpireContext context,
        SplitFormationsRequest request,
        List<UnitInstance> units,
        CancellationToken cancelToken)
    {
        if (units.Select(unit => ForceKey.Of(unit.Id, unit.CommandId)).Distinct().Count() != 1)
        {
            return false;
        }

        int firstUnitId = units[0].Id;
        int? commandId = units[0].CommandId;

        List<int> livingUnitIds = await context.UnitInstances
            .Where(unit => commandId == null ? unit.Id == firstUnitId : unit.CommandId == commandId)
            .Where(unit => unit.HealthyCount + unit.InjuredCount > 0)
            .Select(unit => unit.Id)
            .ToListAsync(cancelToken);

        HashSet<int> listedUnitIds = [.. units.Select(unit => unit.Id)];

        return listedUnitIds.SetEquals(livingUnitIds)
            && listedUnitIds.SetEquals(request.Groups.SelectMany(group => group.Pieces).Select(piece => piece.UnitInstanceId));
    }

    /// <summary>Every reason the Units cannot be cut into these pieces, or nothing when they can.</summary>
    private async Task<List<string>> GetDivisionRefusalsAsync(int playerId, List<UnitInstance> units, List<List<UnitPiece>> groups, CancellationToken cancelToken)
    {
        var tierSizesByTagId = new Dictionary<int, IReadOnlyCollection<int>>();
        List<string> refusals = [];

        foreach (UnitInstance unit in units)
        {
            Tag? tag = GetOrganisationTag(unit);
            UnitPiece[] pieces = [.. groups.SelectMany(group => group).Where(piece => piece.UnitInstanceId == unit.Id)];
            IReadOnlyCollection<int> tierSizes = [];

            if (pieces.Length > 1 && tag is { LeadershipModel: not LeadershipModel.Unled } && tierSizesByTagId.TryGetValue(tag.Id, out tierSizes!) == false)
            {
                tierSizes = await GetTierSizesAsync(playerId, tag.Id, cancelToken);
                tierSizesByTagId[tag.Id] = tierSizes;
            }

            string name = GetName(unit);
            List<string> errors = UnitDivisionRules.ValidatePieces(name, UnitDivisionRules.GetSize(unit, tag), tag, tierSizes, pieces);

            if (errors.Count == 0 && ShareTroops(unit, pieces).Exists(troops => troops.Healthy + troops.Injured == 0))
            {
                errors.Add($"Too few of {name}'s troops are left to divide it that way.");
            }

            refusals.AddRange(errors);
        }

        return refusals;
    }

    private async Task<IReadOnlyCollection<int>> GetTierSizesAsync(int playerId, int tagId, CancellationToken cancelToken)
    {
        ServiceResult<OrganisationStructureView> result = await mediator.Send(new GetOrganisationStructureRequest(playerId, tagId), cancelToken);

        return result is { HasSucceeded: true, SuccessValue: OrganisationStructureView structure } ? FormationSizes.For(structure) : [];
    }

    /// <summary>Reduces each cut Unit to the piece it keeps, builds the rest as new Units, and takes every Unit's movement.</summary>
    private static DividedForce Divide(List<UnitInstance> units, List<List<UnitPiece>> groups)
    {
        List<UnitInstance>[] unitsByGroup = [.. groups.Select(_ => new List<UnitInstance>())];
        List<CutUnit> cutUnits = [];

        foreach (UnitInstance unit in units)
        {
            (int GroupIndex, UnitPiece Piece)[] placed =
            [
                .. groups.SelectMany((group, index) => group.Where(piece => piece.UnitInstanceId == unit.Id).Select(piece => (index, piece)))
            ];

            if (placed.Length == 1)
            {
                unit.CampaignMovementRemaining = 0;
                unitsByGroup[placed[0].GroupIndex].Add(unit);

                continue;
            }

            List<PieceTroops> troops = ShareTroops(unit, [.. placed.Select(place => place.Piece)]);
            List<UnitInstance> newUnits = [];

            // The new Units are built first, while the original still holds the values they copy.
            for (int i = 0; i < placed.Length; i++)
            {
                if (placed[i].Piece.KeepsOriginal == false)
                {
                    UnitInstance newUnit = UnitDivision.CreatePiece(unit, placed[i].Piece.Size, troops[i]);
                    newUnits.Add(newUnit);
                    unitsByGroup[placed[i].GroupIndex].Add(newUnit);
                }
            }

            int keptIndex = Array.FindIndex(placed, place => place.Piece.KeepsOriginal);
            UnitDivision.Reduce(unit, placed[keptIndex].Piece.Size, troops[keptIndex]);
            unitsByGroup[placed[keptIndex].GroupIndex].Add(unit);

            cutUnits.Add(new CutUnit(unit, newUnits));
        }

        return new DividedForce(unitsByGroup, cutUnits);
    }

    /// <summary>
    /// Puts every group of two or more Units in a Command, the first of them in the original one, and leaves lone Units in none.
    /// </summary>
    private static void AssignCommands(List<UnitInstance>[] groups, Command? originalCommand)
    {
        Command? unusedCommand = originalCommand;

        foreach (List<UnitInstance> group in groups)
        {
            Command? command = null;

            if (group.Count > 1)
            {
                command = unusedCommand ?? new Command { GameId = group[0].GameId, OwnerPlayerId = group[0].PlayerId, CampaignMapTileId = group[0].CampaignMapTileId };
                unusedCommand = null;
            }

            foreach (UnitInstance unit in group)
            {
                unit.Command = command;
            }
        }
    }

    private async Task<ServiceResultBase> DivideCargoAsync(AscendantEmpireContext context, List<CutUnit> cutUnits, CancellationToken cancelToken)
    {
        foreach (CutUnit cut in cutUnits)
        {
            ServiceResultBase result = await cargoDivisionService.DivideAsync(context, cut.Original, cut.NewUnits, cancelToken);

            if (result.HasSucceeded == false)
            {
                return result;
            }
        }

        return Succeed();
    }

    /// <summary>The completed order the split is remembered by, written against the original Force.</summary>
    private static ForceOrder BuildOrder(UnitInstance anyOriginalUnit, ForceKey originalForce, List<UnitInstance>[] groups, int roundNumber)
    {
        bool wasCommand = originalForce.Kind == Domain.Enums.RecordType.Command;

        return new ForceOrder
        {
            GameId = anyOriginalUnit.GameId,
            UnitInstanceId = wasCommand ? null : originalForce.Id,
            CommandId = wasCommand ? originalForce.Id : null,
            OrderType = ForceOrderType.SplitForce,
            OrderStatus = ForceOrderStatus.Completed,
            TargetCampaignMapTileId = anyOriginalUnit.CampaignMapTileId,
            CreatedTurnNumber = roundNumber,
            CompletedTurnNumber = roundNumber,
            Participants =
            [
                .. groups.SelectMany((group, index) => group.Select(unit => new ForceOrderParticipant
                {
                    UnitInstanceId = unit.Id,
                    Role = index == 0 ? ForceOrderParticipantRole.Primary : ForceOrderParticipantRole.Result
                }))
            ]
        };
    }

    private ServiceResultBase Refuse(int[] unitIds, IReadOnlyCollection<string> reasons)
    {
        logger.LogInformation("Refused {ActionType} for Unit Instance Ids {UnitInstanceIds}: {Reasons}",
            ForceActionType.SplitForce, string.Join(", ", unitIds), string.Join("; ", reasons));

        return Fail(reasons);
    }

    private static List<PieceTroops> ShareTroops(UnitInstance unit, IReadOnlyCollection<UnitPiece> pieces)
    {
        return UnitDivisionRules.ShareTroops([.. pieces.Select(piece => piece.Size)], unit.HealthyCount, unit.InjuredCount);
    }

    private static Tag? GetOrganisationTag(UnitInstance unit)
    {
        return unit.UnitTemplate.Compiled?.OrganisationTag;
    }

    private static string GetName(UnitInstance unit)
    {
        return unit.Name ?? unit.UnitTemplate.Compiled?.DisplayName ?? unit.UnitTemplate.DisplayName;
    }
}
